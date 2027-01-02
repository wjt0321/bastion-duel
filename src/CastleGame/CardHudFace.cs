using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Custom-painted card face for the opt-in card HUD probe. Sits on top of a real
/// Godot Button (with MouseFilter.Ignore) so click/hotkey/tooltip handling and
/// Disabled state stay on the Button while we paint both thumbnails and text.
/// </summary>
public partial class CardHudFace : Control
{
    private static readonly Color CardBg = UiPalette.Slate;
    private static readonly Color CardBgHover = UiPalette.SlateLight;
    private static readonly Color CardBgDimmed = UiPalette.SlateDeep;
    private static readonly Color CardBorderDimmed = UiPalette.SlateRaised;
    private static readonly Color TextBright = UiPalette.Bone;
    private static readonly Color TextSoft = UiPalette.Ash;
    private static readonly Color TextDimmed = UiPalette.AshDim;
    private static readonly Color BodyDimmed = UiPalette.AshDim.Darkened(0.25f);
    private static readonly Color CostGold = UiPalette.Gold;
    private static readonly Color CostLacksResource = UiPalette.ErrorText;
    private static readonly Color CostDimmedLocked = UiPalette.AshDim;
    private static readonly Color HotkeyBg = UiPalette.BrassHi;
    private static readonly Color HotkeyBgDimmed = UiPalette.Slate;
    private static readonly Color HotkeyTextDimmed = UiPalette.AshDim;
    private static readonly Color HotkeyInk = UiPalette.Ink;
    private static readonly Color StoneLight = Color.FromHtml("#8ea3b6");
    private static readonly Color StoneDark = Color.FromHtml("#5f768c");
    private static readonly Color StoneShadow = Color.FromHtml("#415469");
    private static readonly Color Gold = Color.FromHtml("#f3cb67");
    private static readonly Color Skin = Color.FromHtml("#f0c8a0");

    private Font _font = null!;
    private Font? _titleFont;
    private string _buildingId = string.Empty;
    private string _title = string.Empty;
    private string _bodyText = string.Empty;
    private string _costText = string.Empty;
    private int _costGold;
    private string _hotkeyLabel = string.Empty;
    private string _badge = string.Empty;
    private string _style = CardHudLayout.CompactStyle;
    private Color _accent = UiPalette.Blue;
    private BuildingDefinition _definition = null!;
    private UnitDefinition? _unit;
    private double _intervalSeconds;
    private int _chainDepth;
    private bool _dimmed;
    private bool _lacksResource;
    private UiKit.ActionButtonTone _tone = UiKit.ActionButtonTone.Standard;
    private float _portraitSize;

    private int _titleFontSize = 14;
    private int _unitAnimFrame;

    public int UnitAnimFrame => _unitAnimFrame;

    public void SetUnitAnimFrame(int frame)
    {
        if (_unitAnimFrame == frame)
        {
            return;
        }

        _unitAnimFrame = frame;
        if (PixelArtLibrary.IsLoaded)
        {
            QueueRedraw();
        }
    }
    private int _bodyFontSize = 12;
    private int _costFontSize = 12;
    private readonly int _hotkeyFontSize = 12;
    private readonly int _badgeFontSize = 12;
    private float _titleBaseline;
    private float _bodyBaseline;
    private float _costBaseline;
    private float _hotkeyBaseline;
    private float _badgeBaseline;
    private float _costIconOffset = 20f;
    private Rect2 _hotkeyBadgeLocal;
    private Rect2 _badgeLocal;

    public Rect2 UnitThumbLocalRect { get; private set; }
    public Rect2 BuildingThumbLocalRect { get; private set; }
    public Rect2 TitleLineLocalRect { get; private set; }
    public Rect2 BodyLineLocalRect { get; private set; }
    public Rect2 CostLineLocalRect { get; private set; }

    public Rect2 UnitThumbGlobalRect => new(GlobalPosition + UnitThumbLocalRect.Position, UnitThumbLocalRect.Size);
    public Rect2 BuildingThumbGlobalRect => new(GlobalPosition + BuildingThumbLocalRect.Position, BuildingThumbLocalRect.Size);
    public Rect2 TitleLineGlobalRect => new(GlobalPosition + TitleLineLocalRect.Position, TitleLineLocalRect.Size);
    public Rect2 BodyLineGlobalRect => new(GlobalPosition + BodyLineLocalRect.Position, BodyLineLocalRect.Size);
    public Rect2 CostLineGlobalRect => new(GlobalPosition + CostLineLocalRect.Position, CostLineLocalRect.Size);

    public Font TitleFont => _titleFont ?? _font;
    public string TitleText => _title;
    public string SubtitleText => _bodyText;
    public string CostText => _costText;
    public int AppliedTitleFontSize => _titleFontSize;
    public int AppliedBodyFontSize => _bodyFontSize;
    public int AppliedCostFontSize => _costFontSize;
    public int HotkeyFontSize => _hotkeyFontSize;
    public int BadgeFontSize => _badgeFontSize;
    public bool UnitThumbDrawn { get; private set; }
    public bool BuildingThumbDrawn { get; private set; }
    public bool TextDrawn { get; private set; }

    /// <summary>87.4.2: dock-wide portrait edge shared by every card in the bar.</summary>
    public float PortraitSize => _portraitSize > 0f ? _portraitSize : CardHudLayout.TallIconSize;

    /// <summary>True when the card draws the small building thumbnail (wide cards only).</summary>
    public bool ShowsBuildingThumb { get; private set; }

    /// <summary>True when the cost gets its own line (wide cards only).</summary>
    public bool HasSeparateCostLine { get; private set; }

    public void Configure(
        GameData data,
        SliceConfig effectiveSlice,
        string buildingId,
        string hotkeyLabel,
        string badge,
        string style,
        Font font,
        Color accent,
        int goldCost,
        int lumberCost,
        Font? titleFont = null,
        float portraitSize = 0f)
    {
        _font = font;
        _titleFont = titleFont;
        _buildingId = buildingId;
        _hotkeyLabel = hotkeyLabel;
        _badge = badge;
        _style = style;
        _accent = accent;
        _definition = data.GetBuilding(buildingId);
        _title = ZhHans.Simplify(_definition.Name);
        _unit = _definition.SpawnUnitId is string unitId ? data.GetUnit(unitId) : null;
        _intervalSeconds = _unit is not null
            ? CardHudLayout.SpawnIntervalSeconds(effectiveSlice, _definition, _unit)
            : 0;
        _chainDepth = ComputeDepth(data, _definition);
        _costText = CardHudLayout.CostText(goldCost, lumberCost);
        _costGold = goldCost;
        _portraitSize = portraitSize;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = Vector2.Zero;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        RecomputeLayout();
        QueueRedraw();
    }

    public void SetVisualState(bool dimmed, UiKit.ActionButtonTone tone, int goldCost, int lumberCost, bool lacksResource = false)
    {
        var cost = CardHudLayout.CostText(goldCost, lumberCost);
        var changed = _dimmed != dimmed || _lacksResource != lacksResource || _tone != tone || _costText != cost;
        if (!changed)
        {
            return;
        }

        _dimmed = dimmed;
        _lacksResource = lacksResource;
        _tone = tone;
        _costText = cost;
        _costGold = goldCost;
        RecomputeLayout();
        QueueRedraw();
    }

    private static int ComputeDepth(GameData data, BuildingDefinition definition)
    {
        var depth = 0;
        var current = definition.PreviousBuildingId;
        var guard = 0;
        while (current is not null &&
               data.Buildings.TryGetValue(current, out var parent) &&
               guard++ < 16)
        {
            depth++;
            current = parent.PreviousBuildingId;
        }

        return depth;
    }

    private string BuildBodyText(bool tall)
    {
        if (_unit is not null)
        {
            return ZhHans.Simplify($"{_unit.Name}·{_intervalSeconds:0.#}秒");
        }

        return tall
            ? CardHudLayout.FunctionalBodyTag(_buildingId)
            : ZhHans.Simplify($"{CardHudLayout.FunctionalTag(_buildingId)}·{_costGold}金");
    }

    private void RecomputeLayout()
    {
        if (_font is null)
        {
            return;
        }

        var width = Size.X > 10f ? Size.X : 217f;
        var height = Size.Y > 10f ? Size.Y : CardHudLayout.TallCardHeight;
        var tall = CardHudLayout.IsTall(_style);
        _bodyText = BuildBodyText(tall);

        if (!tall)
        {
            UnitThumbLocalRect = new Rect2(
                CardHudLayout.CompactIconMarginX,
                CardHudLayout.CompactIconMarginY,
                CardHudLayout.CompactIconSize,
                CardHudLayout.CompactIconSize);
            BuildingThumbLocalRect = new Rect2(
                width - CardHudLayout.CompactIconMarginX - CardHudLayout.CompactIconSize,
                CardHudLayout.CompactIconMarginY,
                CardHudLayout.CompactIconSize,
                CardHudLayout.CompactIconSize);
            var textX = UnitThumbLocalRect.End.X + CardHudLayout.CompactTextGap;
            var textW = BuildingThumbLocalRect.Position.X - CardHudLayout.CompactTextGap - textX;
            _titleFontSize = CardHudLayout.FitFontSize(TitleFont, _title, preferred: 14, floor: 12, textW);
            _bodyFontSize = CardHudLayout.FitFontSize(_font, _bodyText, preferred: 12, floor: 12, textW);
            var h1 = TitleFont.GetHeight(_titleFontSize);
            var h2 = _font.GetHeight(_bodyFontSize);
            const float lineGap = 1.5f;
            var top = 4f + Math.Max(0f, (height - 8f - (h1 + h2 + lineGap)) * 0.5f);
            ShowsBuildingThumb = true;
            HasSeparateCostLine = false;
            TitleLineLocalRect = new Rect2(textX, top, textW, h1);
            BodyLineLocalRect = new Rect2(textX, top + h1 + lineGap, textW, h2);
            CostLineLocalRect = new Rect2(textX, BodyLineLocalRect.End.Y, 0f, 0f);
            _titleBaseline = TitleLineLocalRect.Position.Y + TitleFont.GetAscent(_titleFontSize);
            _bodyBaseline = BodyLineLocalRect.Position.Y + _font.GetAscent(_bodyFontSize);
        }
        else
        {
            // 87.4.2: every card in one dock shares a single portrait edge
            // (PortraitSize), so no two cards show the unit at a different scale.
            // Wide cards keep three lines plus a small building thumbnail in the
            // bottom-right corner; narrow cards drop the thumbnail and merge
            // period + cost into one line under the badge row.
            var wide = width >= ProductionBarLayout.WideCardWidth;
            var portrait = Math.Clamp(PortraitSize, 36f, Math.Max(36f, height - CardHudLayout.TallIconMarginY * 2f));
            UnitThumbLocalRect = new Rect2(
                CardHudLayout.TallIconMarginX,
                (height - portrait) * 0.5f,
                portrait,
                portrait);

            // 87.4.3: the title already names the building, so the card spends its
            // width on the portrait and the text lines instead of a second
            // thumbnail -- a 30px building thumb left only 94px, too little for an
            // 8-character name plus a unit/period line.
            ShowsBuildingThumb = false;
            HasSeparateCostLine = wide;
            _costIconOffset = wide ? 20f : 18f;
            BuildingThumbLocalRect = new Rect2(width - 3f, 3f, 0f, 0f);

            var textX = UnitThumbLocalRect.End.X + CardHudLayout.TallTextGap;
            var textW = Math.Max(24f, width - CardHudLayout.TallTextGap - textX);
            var badgeW = ComputeBadgeWidth();
            var badgeX = width - 4f - badgeW;
            _badgeLocal = new Rect2(badgeX, 3f, badgeW, 15f);
            _badgeBaseline = _badgeLocal.Position.Y + (_badgeLocal.Size.Y + _font.GetAscent(_badgeFontSize) - _font.GetDescent(_badgeFontSize)) * 0.5f;

            if (wide)
            {
                var titleW = Math.Max(24f, Math.Min(textW, badgeX - textX - 4f));
                var costTextW = Math.Max(16f, textW - _costIconOffset);
                _titleFontSize = CardHudLayout.FitFontSize(TitleFont, _title, preferred: 15, floor: 12, titleW);
                _bodyFontSize = CardHudLayout.FitFontSize(_font, _bodyText, preferred: 12, floor: 12, textW);
                _costFontSize = CardHudLayout.FitFontSize(_font, _costText, preferred: 12, floor: 12, costTextW);
                var h1 = TitleFont.GetHeight(_titleFontSize);
                var h2 = _font.GetHeight(_bodyFontSize);
                var h3 = _font.GetHeight(_costFontSize);
                var lineGap = 2f;
                var total = h1 + h2 + h3 + lineGap * 2f;
                if (total > height - 4f)
                {
                    lineGap = 1f;
                    total = h1 + h2 + h3 + lineGap * 2f;
                }

                var top = Math.Max(1f, (height - total) * 0.5f);
                TitleLineLocalRect = new Rect2(textX, top, titleW, h1);
                BodyLineLocalRect = new Rect2(textX, top + h1 + lineGap, textW, h2);
                CostLineLocalRect = new Rect2(textX + _costIconOffset, top + h1 + lineGap + h2 + lineGap, costTextW, h3);
                _titleBaseline = TitleLineLocalRect.Position.Y + TitleFont.GetAscent(_titleFontSize);
                _bodyBaseline = BodyLineLocalRect.Position.Y + _font.GetAscent(_bodyFontSize);
                _costBaseline = CostLineLocalRect.Position.Y + _font.GetAscent(_costFontSize);
            }
            else
            {
                _bodyText = BuildNarrowBodyText(textW);
                _titleFontSize = CardHudLayout.FitFontSize(TitleFont, _title, preferred: 15, floor: 12, textW);
                _bodyFontSize = 12;
                _costFontSize = 12;
                var h1 = TitleFont.GetHeight(_titleFontSize);
                var h2 = _font.GetHeight(_bodyFontSize);
                const float lineGap = 2f;
                var top = Math.Max(2f, Math.Min(20f, height - 2f - (h1 + h2 + lineGap)));
                TitleLineLocalRect = new Rect2(textX, top, textW, h1);
                BodyLineLocalRect = new Rect2(textX, top + h1 + lineGap, textW, h2);
                CostLineLocalRect = new Rect2(textX, BodyLineLocalRect.End.Y, 0f, 0f);
                _titleBaseline = TitleLineLocalRect.Position.Y + TitleFont.GetAscent(_titleFontSize);
                _bodyBaseline = BodyLineLocalRect.Position.Y + _font.GetAscent(_bodyFontSize);
            }
        }

        var hotkeyW = CardHudLayout.StringWidth(_font, _hotkeyLabel, _hotkeyFontSize);
        var hotkeyBadgeW = Math.Max(16f, hotkeyW + 6f);
        _hotkeyBadgeLocal = new Rect2(3f, 3f, hotkeyBadgeW, 15f);
        _hotkeyBaseline = _hotkeyBadgeLocal.Position.Y + (_hotkeyBadgeLocal.Size.Y + _font.GetAscent(_hotkeyFontSize) - _font.GetDescent(_hotkeyFontSize)) * 0.5f;

        if (!tall)
        {
            var compactBadgeW = ComputeBadgeWidth();
            _badgeLocal = new Rect2(BuildingThumbLocalRect.End.X - compactBadgeW - 1f, 3f, compactBadgeW, 15f);
            _badgeBaseline = _badgeLocal.Position.Y + (_badgeLocal.Size.Y + _font.GetAscent(_badgeFontSize) - _font.GetDescent(_badgeFontSize)) * 0.5f;
        }
    }

    /// <summary>Width of the top-right level/branch badge (stars + suffix, or plain text).</summary>
    private float ComputeBadgeWidth()
    {
        var (starCount, branchSuffix) = ParseStarBadge(_badge);
        if (starCount > 0)
        {
            const float starPx = 11f;
            const float starGap = 1f;
            var suffixW = string.IsNullOrEmpty(branchSuffix)
                ? 0f
                : CardHudLayout.StringWidth(_font, branchSuffix, _badgeFontSize) + 2f;
            return Math.Max(16f, starCount * starPx + Math.Max(0, starCount - 1) * starGap + suffixW + 6f);
        }

        return Math.Max(15f, CardHudLayout.StringWidth(_font, _badge, _badgeFontSize) + 5f);
    }

    /// <summary>
    /// 87.4.2: one-line "unit · period · cost" for narrow cards. The longest
    /// candidate that fits at the 12px floor wins, so narrow cards never clip.
    /// </summary>
    private string BuildNarrowBodyText(float maxWidth)
    {
        var cost = _costText;
        var candidates = new List<string>();
        if (_unit is not null)
        {
            var unitName = ZhHans.Simplify(_unit.Name);
            var period = ZhHans.Simplify($"{_intervalSeconds:0.#}秒");
            candidates.Add(ZhHans.Simplify($"{unitName}·{period}·{cost}"));
            candidates.Add(ZhHans.Simplify($"{period}·{cost}"));
        }
        else
        {
            candidates.Add(ZhHans.Simplify($"{CardHudLayout.FunctionalTag(_buildingId)}·{cost}"));
        }

        candidates.Add(cost);
        foreach (var candidate in candidates)
        {
            if (CardHudLayout.StringWidth(_font, candidate, 12) <= maxWidth)
            {
                return candidate;
            }
        }

        return candidates[^1];
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationResized && _font is not null)
        {
            RecomputeLayout();
        }
    }

    public override void _Draw()
    {
        UnitThumbDrawn = false;
        BuildingThumbDrawn = false;
        TextDrawn = false;
        if (_font is null || Size.X <= 1f || Size.Y <= 1f)
        {
            return;
        }

        RecomputeLayout();

        var tall = CardHudLayout.IsTall(_style);
        var cardRect = new Rect2(0f, 0f, Size.X, Size.Y);
        var accent = _dimmed ? UiPalette.AshDim : _accent;
        var hovered = GetParent() is Godot.Button parentButton && parentButton.IsHovered();
        var borderColor = _dimmed
            ? CardBorderDimmed
            : _tone switch
            {
                UiKit.ActionButtonTone.Pending => UiPalette.PlayerBarHi,
                UiKit.ActionButtonTone.RecommendedReady => UiPalette.Gold,
                _ => hovered ? accent.Lightened(0.45f) : accent.Lightened(0.22f),
            };
        var bg = _dimmed ? CardBgDimmed : hovered ? CardBgHover : CardBg;

        // Lit cards get a soft outer glow halo so affordable options pop out at
        // a glance; unaffordable/locked cards stay flat matte charcoal.
        if (!_dimmed)
        {
            DrawRoundedBox(
                cardRect.Grow(2f),
                new Color(UiPalette.Ink, 0f),
                new Color(borderColor.R, borderColor.G, borderColor.B, hovered ? 0.34f : 0.20f),
                3f,
                10);
        }

        DrawRoundedBox(cardRect, bg, borderColor, _dimmed ? 1f : hovered ? 2.5f : 2f, tall ? 8 : 7);
        if (!_dimmed)
        {
            DrawRect(new Rect2(10f, Size.Y - 3f, Size.X - 20f, 2f), new Color(accent.R, accent.G, accent.B, 0.72f));
        }

        DrawSoftShadow(UnitThumbLocalRect);
        var iconSize = (int)MathF.Round(UnitThumbLocalRect.Size.X);
        var portraitTex = _unit is not null ? PortraitLibrary.GetHead(_unit.Id, iconSize, _dimmed) : null;
        if (portraitTex is not null)
        {
            DrawTextureRect(portraitTex, UnitThumbLocalRect, false, Colors.White);
        }
        else
        {
            var unitTex = PixelArtLibrary.IsLoaded
                ? PixelArtLibrary.GetCardUnitTexture(_buildingId, _unit?.Id, UnitAnimFrame, iconSize, _dimmed)
                : PixelArtLibrary.GetCardUnitFrame(_buildingId, _unit?.Id, UnitAnimFrame);
            if (unitTex is not null)
            {
                DrawTextureRect(unitTex, UnitThumbLocalRect, false, _dimmed ? new Color(UiPalette.Ash, 0.68f) : Colors.White);
            }
            else
            {
                DrawUnitPortrait(UnitThumbLocalRect.Grow(-2f));
            }
        }

        UnitThumbDrawn = true;

        if (ShowsBuildingThumb)
        {
            DrawSoftShadow(BuildingThumbLocalRect);
            var bIconSize = (int)MathF.Round(BuildingThumbLocalRect.Size.X);
            var buildingTex = PixelArtLibrary.GetCardBuildingTexture(_buildingId, bIconSize, _dimmed) ??
                PixelArtLibrary.GetBuildingTexture(_buildingId);
            if (buildingTex is not null)
            {
                DrawTextureRect(buildingTex, BuildingThumbLocalRect, false, _dimmed ? new Color(UiPalette.Ash, 0.68f) : Colors.White);
            }
            else
            {
                DrawBuildingPortrait(BuildingThumbLocalRect.Grow(-2f));
            }

            BuildingThumbDrawn = true;
        }

        DrawString(
            TitleFont,
            new Vector2(TitleLineLocalRect.Position.X, _titleBaseline),
            _title,
            HorizontalAlignment.Left,
            TitleLineLocalRect.Size.X,
            _titleFontSize,
            _dimmed ? TextDimmed : TextBright);

        DrawString(
            _font,
            new Vector2(BodyLineLocalRect.Position.X, _bodyBaseline),
            _bodyText,
            HorizontalAlignment.Left,
            BodyLineLocalRect.Size.X,
            _bodyFontSize,
            _dimmed ? BodyDimmed : TextSoft);

        if (tall && HasSeparateCostLine)
        {
            var iconDrawSize = Math.Min(16f, _costIconOffset - 2f);
            var goldIcon = PixelArtLibrary.GetUiIconThumb("icon_gold", (int)iconDrawSize);
            if (goldIcon is not null)
            {
                DrawTextureRect(
                    goldIcon,
                    new Rect2(CostLineLocalRect.Position.X - _costIconOffset, CostLineLocalRect.Position.Y + (CostLineLocalRect.Size.Y - iconDrawSize) * 0.5f, iconDrawSize, iconDrawSize),
                    false,
                    _dimmed ? new Color(UiPalette.Bone, 0.28f) : Colors.White);
            }

            DrawString(
                _font,
                new Vector2(CostLineLocalRect.Position.X, _costBaseline),
                _costText,
                HorizontalAlignment.Left,
                CostLineLocalRect.Size.X,
                _costFontSize,
                _dimmed ? (_lacksResource ? CostLacksResource : CostDimmedLocked) : CostGold);
        }

        DrawRoundedBox(_hotkeyBadgeLocal, _dimmed ? HotkeyBgDimmed : HotkeyBg, new Color(UiPalette.Ink, 0), 0f, 3);
        DrawString(
            _font,
            new Vector2(_hotkeyBadgeLocal.Position.X, _hotkeyBaseline),
            _hotkeyLabel,
            HorizontalAlignment.Center,
            _hotkeyBadgeLocal.Size.X,
            _hotkeyFontSize,
            _dimmed ? HotkeyTextDimmed : HotkeyInk);

        DrawRoundedBox(
            _badgeLocal,
            _dimmed ? UiPalette.SlateRaised : UiPalette.Slate,
            _dimmed ? CardBorderDimmed : accent,
            1f,
            3);
        var (drawStars, drawSuffix) = ParseStarBadge(_badge);
        var starTex = drawStars > 0 ? PixelArtLibrary.GetUiIconThumb("icon_star", 12, _dimmed) : null;
        if (drawStars > 0 && starTex is not null)
        {
            const float starPx = 11f;
            const float starGap = 1f;
            var suffixW = string.IsNullOrEmpty(drawSuffix)
                ? 0f
                : CardHudLayout.StringWidth(_font, drawSuffix, _badgeFontSize) + 2f;
            var totalW = drawStars * starPx + Math.Max(0, drawStars - 1) * starGap + suffixW;
            var sx = _badgeLocal.Position.X + (_badgeLocal.Size.X - totalW) * 0.5f;
            var sy = _badgeLocal.Position.Y + (_badgeLocal.Size.Y - starPx) * 0.5f;
            var tint = _dimmed ? new Color(UiPalette.Ash, 0.65f) : Colors.White;
            for (var i = 0; i < drawStars; i++)
            {
                DrawTextureRect(starTex, new Rect2(sx + i * (starPx + starGap), sy, starPx, starPx), false, tint);
            }

            if (!string.IsNullOrEmpty(drawSuffix))
            {
                DrawString(
                    _font,
                    new Vector2(sx + drawStars * starPx + Math.Max(0, drawStars - 1) * starGap + 1f, _badgeBaseline),
                    drawSuffix,
                    HorizontalAlignment.Left,
                    suffixW,
                    _badgeFontSize,
                    _dimmed ? TextDimmed : UiPalette.BrassHi);
            }
        }
        else
        {
            DrawString(
                _font,
                new Vector2(_badgeLocal.Position.X, _badgeBaseline),
                _badge,
                HorizontalAlignment.Center,
                _badgeLocal.Size.X,
                _badgeFontSize,
                _dimmed ? TextDimmed : (drawStars > 0 ? UiPalette.StatGold : accent.Lightened(0.32f)));
        }

        TextDrawn = true;
    }

    private static (int Stars, string Suffix) ParseStarBadge(string badge)
    {
        if (string.IsNullOrEmpty(badge) || badge[0] != '★')
        {
            return (0, string.Empty);
        }

        var count = 0;
        while (count < badge.Length && badge[count] == '★')
        {
            count++;
        }

        return (count, badge[count..]);
    }

    private static void DrawRoundedBoxOn(CanvasItem item, Rect2 rect, Color fill, Color border, float borderWidth, int radius)
    {
        var box = UiKit.MakeFlatBox(fill, border, borderWidth > 0 ? Mathf.Max(1, (int)Mathf.Round(borderWidth)) : 0f, radius);
        item.DrawStyleBox(box, rect);
    }

    private void DrawRoundedBox(Rect2 rect, Color fill, Color border, float borderWidth, int radius) =>
        DrawRoundedBoxOn(this, rect, fill, border, borderWidth, radius);

    private void DrawSoftShadow(Rect2 rect)
    {
        // Ground contact shadow instead of a square frame: transparent pixel
        // art sits directly on the card surface without a sticker outline.
        const int segments = 20;
        var points = new Vector2[segments];
        var cx = rect.Position.X + rect.Size.X * 0.5f;
        var cy = rect.End.Y - 3f;
        var rx = rect.Size.X * 0.40f;
        var ry = 4.2f;
        for (var i = 0; i < segments; i++)
        {
            var a = i * Mathf.Tau / segments;
            points[i] = new Vector2(cx + MathF.Cos(a) * rx, cy + MathF.Sin(a) * ry);
        }

        DrawColoredPolygon(points, new Color(UiPalette.Ink, _dimmed ? 0.22f : 0.38f));
    }

    private Color C(Color color)
    {
        if (!_dimmed)
        {
            return color;
        }

        var gray = (color.R + color.G + color.B) / 3f * 0.58f;
        return new Color(gray, gray * 1.02f, gray * 1.08f, color.A);
    }

    private void DrawUnitPortrait(Rect2 inner)
    {
        var scale = inner.Size.X / 32f;
        Vector2 P(float x, float y) => inner.Position + new Vector2(x * scale, y * scale);
        Vector2[] Poly(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (var i = 0; i < pts.Length; i++)
            {
                pts[i] = P(xy[i * 2], xy[i * 2 + 1]);
            }

            return pts;
        }

        Rect2 R(float x, float y, float w, float h) => new(P(x, y), new Vector2(w * scale, h * scale));
        void Seg(float x1, float y1, float x2, float y2, Color color, float width) =>
            DrawLine(P(x1, y1), P(x2, y2), C(color), Math.Max(1f, width * scale), true);
        void Ring(Vector2 center, float radius, Color color, float width) =>
            DrawArc(center, radius * scale, 0f, Mathf.Tau, 28, C(color), Math.Max(1f, width * scale), true);

        DrawRect(R(1, 1, 30, 18), C(new Color(_accent.R, _accent.G, _accent.B, 0.12f)));
        DrawRect(R(1, 26, 30, 5), C(new Color("#0a121a")));
        DrawCircle(P(16, 27), 9 * scale, C(new Color(0f, 0f, 0f, 0.35f)));

        if (_unit is null)
        {
            DrawFunctionalEmblem(P, R);
            return;
        }

        var unit = _unit;
        var simpleName = ZhHans.Simplify(unit.Name);
        var isCaster = unit.PrimaryAttack.Type is AttackType.Magic or AttackType.Chaos;
        var isSiege = unit.IsMechanical || unit.PrimaryAttack.Type == AttackType.Siege || simpleName.Contains("炮") || simpleName.Contains("砲");
        var isGun = simpleName.Contains("枪") || simpleName.Contains("炮") || simpleName.Contains("砲");

        if (unit.IsFlying)
        {
            DrawColoredPolygon(Poly(4, 22, 1, 8, 8, 3, 13, 15), C(new Color("#e6c98c")));
            DrawColoredPolygon(Poly(28, 22, 31, 8, 24, 3, 19, 15), C(new Color("#e6c98c")));
            DrawColoredPolygon(Poly(6, 20, 4, 10, 10, 7, 12, 15), C(new Color("#c49a58")));
            DrawCircle(P(16, 20), 5.5f * scale, C(new Color("#f0dcc0")));
            DrawCircle(P(16, 13), 3.6f * scale, C(new Color("#f7e9d0")));
            DrawColoredPolygon(Poly(14.5f, 14, 17.5f, 14, 16, 17.5f), C(Gold));
            Seg(20, 18, 28, 8, new Color("#b8c9d8"), 1.8f);
            DrawColoredPolygon(Poly(27, 9, 30, 5, 29, 10), C(Color.FromHtml("#d9f0ff")));
            Ring(P(16, 10), 6.5f, Gold, 1.2f);
            return;
        }

        if (isSiege)
        {
            DrawRect(R(6, 19, 20, 7), C(new Color("#6f8394")));
            DrawRect(R(6, 19, 20, 2), C(new Color("#9eb3c4")));
            foreach (var wx in new[] { 10f, 22f })
            {
                DrawCircle(P(wx, 26), 4.2f * scale, C(new Color("#24313d")));
                DrawArc(P(wx, 26), 4.2f * scale, 0f, Mathf.Tau, 20, C(new Color("#8ea3b6")), 1.4f * scale, true);
                DrawCircle(P(wx, 26), 1.4f * scale, C(new Color("#9eb3c4")));
            }

            Seg(13, 20, 27, 11, new Color("#aebfce"), 5f);
            Seg(14, 18.5f, 26, 10, new Color("#dce7f0"), 1.6f);
            DrawRect(R(24, 8, 4, 5), C(StoneDark));
            DrawCircle(P(28, 10), 2f * scale, C(_accent.Lightened(0.3f)));
            return;
        }

        if (isCaster)
        {
            var robe = _accent.Darkened(0.2f);
            DrawColoredPolygon(Poly(8, 28, 11, 17, 21, 17, 24, 28), C(robe));
            DrawColoredPolygon(Poly(14, 17, 18, 17, 19, 28, 13, 28), C(_accent.Lightened(0.15f)));
            DrawCircle(P(16, 12), 3.8f * scale, C(Skin));
            DrawColoredPolygon(Poly(9, 10.5f, 16, 2.5f, 23, 10.5f), C(robe.Lightened(0.1f)));
            DrawRect(R(8, 10, 16, 2.2f), C(robe.Darkened(0.2f)));
            Seg(25, 9, 25, 28, new Color("#b08957"), 1.8f);
            DrawCircle(P(25, 7.5f), 3.2f * scale, C(new Color(_accent.R, _accent.G, _accent.B, 0.3f)));
            DrawCircle(P(25, 7.5f), 2f * scale, C(Gold.Lightened(0.15f)));
            if (unit.IsLegendary)
            {
                Ring(P(16, 8), 9f, Gold, 1.4f);
            }

            return;
        }

        if (unit.PrimaryAttack.Type == AttackType.Pierce)
        {
            if (isGun)
            {
                DrawRect(R(10, 17, 12, 11), C(new Color("#4b6a68")));
                DrawRect(R(8, 16, 5, 5), C(StoneDark));
                DrawRect(R(19, 16, 5, 5), C(StoneDark));
                DrawCircle(P(16, 11.5f), 3.8f * scale, C(Skin));
                DrawRect(R(10.5f, 7, 11, 3.5f), C(new Color("#54748c")));
                DrawRect(R(10, 10, 12, 1.6f), C(new Color("#334a5e")));
                Seg(12, 22, 19, 19, new Color("#9c6b43"), 3f);
                Seg(18, 19.5f, 28, 15.5f, new Color("#cbd8e4"), 2.4f);
            }
            else
            {
                DrawColoredPolygon(Poly(9, 28, 11, 17, 21, 17, 23, 28), C(new Color("#3f8d74")));
                DrawCircle(P(16, 11), 3.8f * scale, C(Skin));
                DrawColoredPolygon(Poly(11, 11, 12, 5, 19, 4, 21, 11, 18, 8, 13, 8), C(new Color("#e3c270")));
                DrawColoredPolygon(Poly(11, 10, 8, 9, 10.5f, 13), C(Skin));
                DrawRect(R(10, 20, 12, 2), C(new Color("#d8b25c")));
                var bowPoints = new Vector2[13];
                for (var i = 0; i < bowPoints.Length; i++)
                {
                    var t = i / 12f;
                    var angle = Mathf.Lerp(-1.2f, 1.2f, t);
                    bowPoints[i] = P(21f + Mathf.Cos(angle) * 7f, 17f + Mathf.Sin(angle) * 11f);
                }

                DrawPolyline(bowPoints, C(new Color("#c99a5b")), Math.Max(1.5f, 2f * scale), true);
                Seg(23.5f, 7.5f, 23.5f, 26.5f, new Color("#e6eef4"), 0.9f);
                Seg(12, 17, 28, 17, new Color("#d9c39a"), 1.3f);
                DrawColoredPolygon(Poly(28, 17, 25, 15.5f, 25, 18.5f), C(new Color("#eef7ff")));
            }

            if (unit.IsLegendary)
            {
                DrawColoredPolygon(Poly(12, 5, 13, 1.5f, 16, 4, 19, 1.5f, 20, 5), C(Gold));
            }

            return;
        }

        if (unit.PrimaryAttack.Type == AttackType.Hero || unit.IsLegendary)
        {
            DrawRect(R(6, 16, 7, 6), C(Gold.Darkened(0.1f)));
            DrawRect(R(19, 16, 7, 6), C(Gold.Darkened(0.1f)));
            DrawRect(R(11, 17, 10, 11), C(StoneLight));
            DrawRect(R(13, 4, 6, 4), C(_accent));
            DrawRect(R(12, 6, 8, 10), C(StoneLight));
            DrawRect(R(13, 10, 6, 2), C(new Color("#182430")));
            DrawRect(R(3, 17, 8, 11), C(_accent));
            DrawRect(R(6, 19, 2, 7), C(Gold));
            Seg(25, 12, 28, 27, new Color("#e3edf5"), 2.4f);
            Seg(23, 16, 27, 15, C(Gold), 1.8f);
            return;
        }

        var tabard = _accent.Darkened(0.12f);
        DrawRect(R(7, 16, 5, 5), C(StoneLight));
        DrawRect(R(20, 16, 5, 5), C(StoneLight));
        DrawRect(R(10, 17, 12, 11), C(tabard));
        DrawRect(R(10, 23, 12, 2), C(new Color("#2b2220")));
        DrawCircle(P(16, 11), 3.8f * scale, C(Skin));
        DrawColoredPolygon(Poly(11.5f, 11, 12, 6, 20, 6, 20.5f, 11), C(StoneLight));
        DrawRect(R(15.2f, 9, 1.6f, 5), C(StoneDark));
        DrawCircle(P(7, 21), 4.5f * scale, C(StoneDark));
        DrawCircle(P(7, 21), 3.2f * scale, C(tabard.Lightened(0.2f)));
        Seg(25, 12, 27.5f, 27, new Color("#e3edf5"), 2.2f);
        Seg(22.5f, 16, 26.5f, 15, C(Gold), 1.8f);
    }

    private void DrawFunctionalEmblem(Func<float, float, Vector2> p, Func<float, float, float, float, Rect2> r)
    {
        var glow = new Color(Gold.R, Gold.G, Gold.B, _dimmed ? 0.35f : 0.95f);
        switch (_buildingId)
        {
            case "h008":
                // Crossbow / tower shot emblem.
                DrawArc(p(16, 16), 9f, 0f, Mathf.Tau, 28, C(glow), 1.6f, true);
                DrawArc(p(16, 16), 4.5f, 0f, Mathf.Tau, 20, C(glow), 1.3f, true);
                DrawLine(p(7, 24), p(23, 8), C(glow), 2.2f, true);
                DrawColoredPolygon(new[] { p(24, 7), p(17, 8), p(22, 13) }, C(glow));
                break;
            case "h010":
                // Rally horn with sound waves.
                DrawColoredPolygon(new[] { p(5, 17), p(17, 9), p(17, 23), p(5, 20) }, C(glow));
                DrawRect(r(5, 16, 5, 5), C(glow));
                DrawArc(p(17, 16), 6f, -0.9f, 0.9f, 12, C(glow), 1.6f, true);
                DrawArc(p(17, 16), 10.5f, -0.9f, 0.9f, 14, C(glow), 1.5f, true);
                break;
            case "h001":
                // Cannon barrel and bursting shell.
                DrawLine(p(6, 22), p(20, 11), C(StoneLight), 6f, true);
                DrawLine(p(7, 21), p(19, 12), C(new Color("#d4e2ee")), 2f, true);
                for (var i = 0; i < 6; i++)
                {
                    var a = i * Mathf.Tau / 6f;
                    DrawLine(
                        p(24 + Mathf.Cos(a) * 2.5f, 9 + Mathf.Sin(a) * 2.5f),
                        p(24 + Mathf.Cos(a) * 5.5f, 9 + Mathf.Sin(a) * 5.5f),
                        C(new Color("#ff9a4a")),
                        1.8f,
                        true);
                }

                DrawCircle(p(24, 9), 2.6f, C(Gold));
                break;
            case "h005":
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Mathf.Pi / 4f;
                    DrawLine(
                        p(16 + Mathf.Cos(a) * 5f, 16 + Mathf.Sin(a) * 5f),
                        p(16 + Mathf.Cos(a) * 12f, 16 + Mathf.Sin(a) * 12f),
                        C(glow),
                        1.8f,
                        true);
                }

                DrawCircle(p(16, 16), 5.5f, C(glow));
                DrawCircle(p(16, 16), 3f, C(Color.FromHtml("#fff8dc")));
                break;
            case "h00Z":
                DrawArc(p(16, 16), 9f, 0f, Mathf.Tau, 28, C(new Color("#e58ad8")), 2f, true);
                DrawArc(p(16, 16), 5f, 0f, Mathf.Tau, 24, C(new Color("#c58cff")), 1.6f, true);
                for (var i = 0; i < 4; i++)
                {
                    var a = i * Mathf.Pi * 0.5f + 0.4f;
                    DrawCircle(p(16 + Mathf.Cos(a) * 9f, 16 + Mathf.Sin(a) * 9f), 1.8f, C(Gold));
                }

                DrawCircle(p(16, 16), 2.5f, C(Color.FromHtml("#f5d6ff")));
                break;
            default:
                DrawColoredPolygon(new[] { p(3, 14), p(12, 10), p(12, 14), p(5, 19) }, C(new Color("#f0d48a")));
                DrawColoredPolygon(new[] { p(29, 14), p(20, 10), p(20, 14), p(27, 19) }, C(new Color("#f0d48a")));
                DrawRect(r(13.5f, 6, 5, 19), C(glow));
                DrawRect(r(9, 11, 14, 5), C(glow));
                DrawCircle(p(16, 15), 12f, C(new Color(Gold.R, Gold.G, Gold.B, 0.14f)));
                DrawArc(p(16, 15), 12f, 0f, Mathf.Tau, 32, C(glow), 1.3f, true);
                break;
        }
    }

    private void DrawBuildingPortrait(Rect2 inner)
    {
        var scale = inner.Size.X / 32f;
        Vector2 P(float x, float y) => inner.Position + new Vector2(x * scale, y * scale);
        Vector2[] Poly(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (var i = 0; i < pts.Length; i++)
            {
                pts[i] = P(xy[i * 2], xy[i * 2 + 1]);
            }

            return pts;
        }

        Rect2 R(float x, float y, float w, float h) => new(P(x, y), new Vector2(w * scale, h * scale));
        var roof = _accent.Darkened(0.22f);
        var roofLight = _accent.Lightened(0.08f);

        DrawRect(R(1, 1, 30, 30), C(new Color(_accent.R, _accent.G, _accent.B, 0.1f)));
        DrawCircle(P(16, 17), 12f * scale, C(new Color(_accent.R, _accent.G, _accent.B, 0.14f)));
        DrawRect(R(2, 27, 28, 4), C(StoneShadow));
        DrawRect(R(3, 26.5f, 26, 1.5f), C(StoneDark));

        var unitType = _unit?.PrimaryAttack.Type;
        var isMageTower = unitType is AttackType.Magic or AttackType.Chaos || _buildingId is "h005" or "h00Z";
        var isFactory = _definition.Kind == "oC" || unitType == AttackType.Siege;
        var isTower = _definition.Kind == "VC";

        if (isTower)
        {
            DrawRect(R(9, 12, 14, 15), C(StoneLight));
            DrawRect(R(18, 12, 5, 15), C(StoneDark));
            for (var i = 0; i < 4; i++)
            {
                DrawRect(R(8 + i * 4.2f, 8.5f, 3f, 4f), C(StoneLight));
            }

            DrawRect(R(14.5f, 16, 3, 6), C(new Color("#14202c")));
            DrawLine(P(16, 8), P(16, 3), C(StoneLight), 1.2f, true);
            DrawColoredPolygon(Poly(16, 3, 21, 4, 16, 5.5f), C(roof.Lightened(0.2f)));
            return;
        }

        if (isFactory)
        {
            DrawRect(R(5, 17, 22, 10), C(StoneDark));
            DrawRect(R(5, 17, 19, 10), C(StoneLight));
            DrawColoredPolygon(Poly(4, 17, 10, 11, 10, 17, 17, 11, 17, 17, 24, 11, 28, 17), C(roof));
            DrawRect(R(22, 7, 3, 7), C(StoneDark));
            DrawRect(R(12, 20, 7, 7), C(new Color("#14202c")));
            DrawCircle(P(8, 22), 2.5f * scale, C(Gold.Darkened(0.15f)));
            return;
        }

        if (isMageTower)
        {
            if (_chainDepth >= 1)
            {
                DrawRect(R(5, 18, 6, 9), C(StoneDark));
                DrawColoredPolygon(Poly(4, 18, 8, 12, 12, 18), C(roof));
            }

            DrawRect(R(11, 12, 10, 15), C(StoneLight));
            DrawRect(R(18, 12, 3, 15), C(StoneDark));
            DrawColoredPolygon(Poly(8, 13, 16, 3, 24, 13), C(roofLight));
            DrawCircle(P(16, 18), 2.5f * scale, C(new Color("#ffe3a1")));
            DrawRect(R(14, 23, 4, 4), C(new Color("#14202c")));
            DrawCircle(P(16, 3), 1.8f * scale, C(Gold));
            if (_chainDepth >= 2 || _definition.IsLegendary)
            {
                DrawColoredPolygon(Poly(11, 8, 12, 4.5f, 14, 7, 16, 4, 18, 7, 20, 4.5f, 21, 8), C(new Color(Gold.R, Gold.G, Gold.B, 0.85f)));
            }

            return;
        }

        if (_chainDepth >= 1)
        {
            DrawRect(R(4, 19, 6, 8), C(StoneDark));
            DrawColoredPolygon(Poly(3, 19, 7, 14, 11, 19), C(roof.Darkened(0.12f)));
        }

        DrawRect(R(8, 16, 17, 11), C(StoneLight));
        DrawRect(R(20, 16, 5, 11), C(StoneDark));
        DrawColoredPolygon(Poly(5, 16.5f, 16.5f, 8, 28, 16.5f), C(roofLight));
        DrawPolyline(Poly(5, 16.5f, 16.5f, 8, 28, 16.5f), C(roof), Math.Max(1.2f, 1.6f * scale), true);
        DrawRect(R(13.5f, 21, 5, 6), C(new Color("#14202c")));
        DrawRect(R(11, 18.5f, 3, 2), C(new Color("#ffe3a1")));
        DrawRect(R(20, 18.5f, 3, 2), C(new Color("#ffe3a1")));

        if (_chainDepth >= 2 || _definition.IsLegendary)
        {
            DrawCircle(P(16.5f, 8.5f), 3.2f * scale, C(Gold));
        }

        DrawLine(P(16.5f, 8), P(16.5f, 3), C(StoneLight), 1.3f, true);
        DrawColoredPolygon(Poly(16.5f, 3, 22, 4.2f, 16.5f, 5.5f), C(Gold));
    }
}
