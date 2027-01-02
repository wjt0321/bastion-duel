using BastionDuel.Core.Data;
using Godot;

namespace BastionDuel.Game;

/// <summary>Geometry and fit-check report for the opt-in card HUD probe.</summary>
public sealed record CardHudCheckReport(
    int ExpectedCount,
    int CardCount,
    bool LeftIconOk,
    bool RightIconOk,
    bool TextOk,
    int OverlapCount,
    int OutOfBoundsCount,
    int MinFont,
    int MinBodyFont,
    float MaxTitleWidth,
    float MaxTitleAllocWidth,
    float MaxBodyWidth,
    float MaxBodyAllocWidth,
    float MinCardGapX,
    float MinRowGapY,
    float PanelTopY,
    float CardBottomY,
    bool PortraitUniformOk,
    bool Passed)
{
    public string ToProbeLogLine(string style, string raceLabel) =>
        $"[BastionDuel] card hud probe style={style} race={raceLabel} " +
        $"cards={CardCount}/{ExpectedCount} " +
        $"leftIconOk={leftIconOk} rightIconOk={rightIconOk} textOk={textOk} " +
        $"overlapCount={OverlapCount} outOfBounds={OutOfBoundsCount} minFont={MinFont} bodyMinFont={MinBodyFont} " +
        $"titleW={MaxTitleWidth:0.0}/{MaxTitleAllocWidth:0.0} " +
        $"bodyW={MaxBodyWidth:0.0}/{MaxBodyAllocWidth:0.0} " +
        $"minGapX={MinCardGapX:0.0} minGapY={MinRowGapY:0.0} " +
        $"panelTop={PanelTopY:0} cardBottom={CardBottomY:0} " +
        $"portraitUniform={portraitUniformOk} " +
        $"result={(Passed ? "PASS" : "FAIL")}";

    private string portraitUniformOk => PortraitUniformOk.ToString();
    private string leftIconOk => LeftIconOk.ToString();
    private string rightIconOk => RightIconOk.ToString();
    private string textOk => TextOk.ToString();
}

/// <summary>
/// Pure layout math for the experimental card-style bottom bar. Never used
/// unless --card-hud-probe / --card-hud-style is passed on the command line.
/// </summary>
public static class CardHudLayout
{
    public const string CompactStyle = "compact";
    public const string TallStyle = "tall";

    // Compact keeps ProductionBarLayout's exact rects and legend footprint.
    public const float CompactIconSize = 40f;
    public const float CompactIconMarginX = 5f;
    public const float CompactIconMarginY = 12f;
    public const float CompactTextGap = 4f;

    // Tall raises the bottom HUD panel to 784 (still below lane bottom 676 and
    // above lower-plot row-0 building bottoms at 764) and stacks three 80px rows.
    public const float TallPanelTop = 848f;
    public const float TallCardHeight = 64f;
    public const float TallFirstRowY = 860f;
    public const float TallRowPitch = 72f;
    public const float TallIconSize = 54f;
    public const float TallIconMarginX = 5f;
    public const float TallIconMarginY = 5f;
    public const float TallTextGap = 6f;

    public static bool IsTall(string style) =>
        string.Equals(style, TallStyle, StringComparison.Ordinal);

    public static float RowTopFor(int row, string style) =>
        IsTall(style)
            ? TallFirstRowY + row * TallRowPitch
            : ProductionBarLayout.FirstRowY + row * ProductionBarLayout.RowPitch;

    public static Rect2 CardRectFor(ProductionBarLayout layout, int actionIndex, string style)
    {
        var cell = layout.Cells[actionIndex];
        if (!IsTall(style))
        {
            return cell.Rect;
        }

        return new Rect2(
            cell.Rect.Position.X,
            RowTopFor(cell.Row, style),
            cell.Rect.Size.X,
            TallCardHeight);
    }

    public static Rect2 LegendRectFor(ProductionBarLayout layout, string style)
    {
        if (!IsTall(style))
        {
            return layout.LegendRect;
        }

        var legendRow = Math.Abs(layout.LegendRect.Position.Y - ProductionBarLayout.FirstRowY) < 0.5f ? 0 : 1;
        return new Rect2(
            layout.LegendRect.Position.X,
            RowTopFor(legendRow, style),
            layout.LegendRect.Size.X,
            TallCardHeight);
    }

    public static double SpawnIntervalSeconds(SliceConfig effectiveSlice, BuildingDefinition definition, UnitDefinition unit)
    {
        var production = effectiveSlice.ProductionRules;
        if (production is not null &&
            production.SpawnIntervalSecondsByBuildingId.TryGetValue(definition.Id, out var overrideSeconds) &&
            overrideSeconds > 0)
        {
            return overrideSeconds;
        }

        return unit.SpawnIntervalSeconds;
    }

    public static string FunctionalTag(string buildingId) => buildingId switch
    {
        "h059" => "复活光环",
        "h00Z" => "变羊",
        "h005" => "光束",
        "h008" => "守护塔",
        "h010" => "攻速环",
        "h001" => "火炮击",
        "h05G" => "复制环",
        "h00G" => "回血环",
        "h00I" => "地震环",
        "h00N" => "海啸",
        "h00M" => "夺控",
        "h01M" => "寄生" ,
        "h01F" => "火山",
        "h01E" => "地拳",
        "h056" => "抽骷",
        "h00A" => "死点",
        "h01Q" => "腐朽",
        "h04K" => "痛井",
        "h04R" => "触手",
        "h04T" => "减甲",
        _ => "功能",
    };

    public static string FunctionalBodyTag(string buildingId) => buildingId switch
    {
        "h059" => "复活光环",
        "h00Z" => "变羊控制",
        "h005" => "光束攻击",
        "h008" => "守护箭塔",
        "h010" => "攻速光环",
        "h001" => "远程炮击",
        "h05G" => "复制光环",
        "h00G" => "生命恢复",
        "h00I" => "地震减速",
        "h00N" => "海啸打击",
        "h00M" => "永久夺控",
        "h01M" => "噩梦寄生",
        "h01F" => "火山喷发",
        "h01E" => "地狱之拳",
        "h056" => "抽尸召唤",
        "h00A" => "死亡点名",
        "h01Q" => "腐朽侵蚀",
        "h04K" => "痛苦打击",
        "h04R" => "触手监狱",
        "h04T" => "腐败减甲",
        _ => "功能辅助",
    };

    public static string CostText(int gold, int lumber) =>
        lumber > 0 ? $"{gold}金+{lumber}木" : $"{gold}金";

    public static int FitFontSize(Font font, string text, int preferred, int floor, float maxWidth)
    {
        for (var size = preferred; size >= floor; size--)
        {
            if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X <= maxWidth)
            {
                return size;
            }
        }

        return floor;
    }

    public static float StringWidth(Font font, string text, int size) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;

    public static CardHudCheckReport Verify(
        IReadOnlyList<CardHudFace> faces,
        IReadOnlyList<Button> buttons,
        IEnumerable<Button> toolButtons,
        string style,
        Font font,
        float screenWidth = UiLayout.Width,
        float screenHeight = UiLayout.Height)
    {
        var expected = buttons.Count;
        var countOk = faces.Count == expected && expected > 0;
        var leftIconOk = countOk;
        var rightIconOk = countOk;
        var textOk = countOk;
        var overlapCount = 0;
        var outOfBounds = 0;
        var minFont = int.MaxValue;
        var minBodyFont = int.MaxValue;
        float maxTitleW = 0f, maxTitleAlloc = 0f, maxBodyW = 0f, maxBodyAlloc = 0f;
        var panelTop = IsTall(style) ? TallPanelTop : UiLayout.BottomPanelTop;
        float cardBottom = 0f;
        float minGapX = float.MaxValue;
        float minGapY = float.MaxValue;

        var cardRects = new List<Rect2>(buttons.Count);
        foreach (var button in buttons)
        {
            cardRects.Add(button.GetGlobalRect());
        }

        for (var i = 0; i < Math.Min(faces.Count, cardRects.Count); i++)
        {
            var face = faces[i];
            var card = cardRects[i];
            cardBottom = Math.Max(cardBottom, card.End.Y);
            if (card.Position.X < -0.5f || card.Position.Y < -0.5f ||
                card.End.X > screenWidth + 0.5f || card.End.Y > screenHeight + 0.5f)
            {
                outOfBounds++;
            }

            var unitThumb = face.UnitThumbGlobalRect;
            var buildingThumb = face.BuildingThumbGlobalRect;
            var titleLine = face.TitleLineGlobalRect;
            var bodyLine = face.BodyLineGlobalRect;
            var costLine = face.CostLineGlobalRect;

            if (!face.UnitThumbDrawn || unitThumb.Size.X < 36f || unitThumb.Size.Y < 36f ||
                !card.Encloses(unitThumb) || unitThumb.Intersects(titleLine) ||
                (IsTall(style) && (unitThumb.Intersects(bodyLine) || unitThumb.Intersects(costLine))))
            {
                leftIconOk = false;
            }

            if (face.ShowsBuildingThumb &&
                (!face.BuildingThumbDrawn || buildingThumb.Size.X < 24f || buildingThumb.Size.Y < 24f ||
                 !card.Encloses(buildingThumb) || buildingThumb.Intersects(titleLine) ||
                 (IsTall(style) && (buildingThumb.Intersects(bodyLine) || buildingThumb.Intersects(costLine)))))
            {
                rightIconOk = false;
            }

            var titleW = StringWidth(face.TitleFont, face.TitleText, face.AppliedTitleFontSize);
            var bodyW = StringWidth(font, face.SubtitleText, face.AppliedBodyFontSize);
            maxTitleW = Math.Max(maxTitleW, titleW);
            maxTitleAlloc = Math.Max(maxTitleAlloc, face.TitleLineLocalRect.Size.X);
            maxBodyW = Math.Max(maxBodyW, bodyW);
            maxBodyAlloc = Math.Max(maxBodyAlloc, face.BodyLineLocalRect.Size.X);

            var textLinesFit =
                face.TextDrawn &&
                !string.IsNullOrWhiteSpace(face.TitleText) &&
                !string.IsNullOrWhiteSpace(face.SubtitleText) &&
                card.Encloses(titleLine) &&
                card.Encloses(bodyLine) &&
                !titleLine.Intersects(bodyLine) &&
                titleW <= face.TitleLineLocalRect.Size.X + 0.01f &&
                bodyW <= face.BodyLineLocalRect.Size.X + 0.01f &&
                !face.TitleText.Contains("…", StringComparison.Ordinal) &&
                !face.SubtitleText.Contains("…", StringComparison.Ordinal) &&
                HasNoRawCode(face.TitleText) &&
                HasNoRawCode(face.SubtitleText);

            if (IsTall(style) && face.HasSeparateCostLine)
            {
                var costW = StringWidth(font, face.CostText, face.AppliedCostFontSize);
                textLinesFit = textLinesFit &&
                    !string.IsNullOrWhiteSpace(face.CostText) &&
                    card.Encloses(costLine) &&
                    !bodyLine.Intersects(costLine) &&
                    costW <= face.CostLineLocalRect.Size.X + 0.01f &&
                    HasNoRawCode(face.CostText);
                minFont = Math.Min(minFont, face.AppliedCostFontSize);
                maxBodyW = Math.Max(maxBodyW, costW);
                maxBodyAlloc = Math.Max(maxBodyAlloc, face.CostLineLocalRect.Size.X);
            }

            if (!textLinesFit)
            {
                textOk = false;
            }

            minFont = Math.Min(minFont, face.AppliedTitleFontSize);
            minFont = Math.Min(minFont, face.AppliedBodyFontSize);
            minBodyFont = Math.Min(minBodyFont, face.AppliedTitleFontSize);
            minBodyFont = Math.Min(minBodyFont, face.AppliedBodyFontSize);
            if (IsTall(style) && face.HasSeparateCostLine)
            {
                minBodyFont = Math.Min(minBodyFont, face.AppliedCostFontSize);
            }
            minFont = Math.Min(minFont, face.HotkeyFontSize);
            minFont = Math.Min(minFont, face.BadgeFontSize);
        }

        for (var a = 0; a < cardRects.Count; a++)
        {
            for (var b = a + 1; b < cardRects.Count; b++)
            {
                if (cardRects[a].Intersects(cardRects[b]))
                {
                    overlapCount++;
                }

                AccumulateGaps(cardRects[a], cardRects[b], ref minGapX, ref minGapY);
            }
        }

        foreach (var tool in toolButtons)
        {
            if (tool is null || !tool.Visible)
            {
                continue;
            }

            var toolRect = tool.GetGlobalRect();
            foreach (var card in cardRects)
            {
                if (card.Intersects(toolRect))
                {
                    overlapCount++;
                }
            }
        }

        // Status strip ink must sit above every card row (no overlap on the strip).
        var minCardTop = cardRects.Count > 0 ? cardRects.Min(rect => rect.Position.Y) : 0f;
        var statusBottom = UiLayout.StatusBarRect.End.Y;
        if (minCardTop < statusBottom)
        {
            overlapCount++;
        }

        if (minGapX == float.MaxValue)
        {
            minGapX = 0f;
        }

        if (minGapY == float.MaxValue)
        {
            minGapY = 0f;
        }

        if (minFont == int.MaxValue)
        {
            minFont = 0;
        }

        // 87.4.2: every card must show its unit portrait at the same edge, so a
        // dock never mixes a large and a small portrait.
        var portraitUniform = faces.Count > 0;
        if (faces.Count > 0)
        {
            var reference = faces[0].UnitThumbGlobalRect.Size;
            foreach (var f in faces)
            {
                var size = f.UnitThumbGlobalRect.Size;
                if (size.X < 36f || Math.Abs(size.X - reference.X) > 0.5f || Math.Abs(size.Y - reference.Y) > 0.5f)
                {
                    portraitUniform = false;
                }
            }
        }

        var passed = countOk && leftIconOk && rightIconOk && textOk && portraitUniform &&
                     overlapCount == 0 && outOfBounds == 0;
        return new CardHudCheckReport(
            ExpectedCount: expected,
            CardCount: faces.Count,
            LeftIconOk: leftIconOk,
            RightIconOk: rightIconOk,
            TextOk: textOk,
            OverlapCount: overlapCount,
            OutOfBoundsCount: outOfBounds,
            MinFont: minFont,
            MinBodyFont: minBodyFont,
            MaxTitleWidth: maxTitleW,
            MaxTitleAllocWidth: maxTitleAlloc,
            MaxBodyWidth: maxBodyW,
            MaxBodyAllocWidth: maxBodyAlloc,
            MinCardGapX: minGapX,
            MinRowGapY: minGapY,
            PanelTopY: panelTop,
            CardBottomY: cardBottom,
            PortraitUniformOk: portraitUniform,
            Passed: passed);
    }

    private static bool HasNoRawCode(string text)
    {
        for (var index = 0; index + 3 < text.Length; index++)
        {
            var c0 = text[index];
            if (!((c0 >= 'A' && c0 <= 'Z') || (c0 >= 'a' && c0 <= 'z')))
            {
                continue;
            }

            if (c0 == 'M' && text[index + 1] == '1' && text[index + 2] == 'A' && text[index + 3] == '2')
            {
                continue;
            }

            var prevOk = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            var nextOk = index + 4 >= text.Length || !char.IsLetterOrDigit(text[index + 4]);
            if (prevOk && nextOk && char.IsDigit(text[index + 1]) &&
                char.IsLetterOrDigit(text[index + 2]) && char.IsLetterOrDigit(text[index + 3]))
            {
                return false;
            }
        }

        return true;
    }

    private static void AccumulateGaps(Rect2 a, Rect2 b, ref float minGapX, ref float minGapY)
    {
        var overlapY = Math.Min(a.End.Y, b.End.Y) - Math.Max(a.Position.Y, b.Position.Y);
        var overlapX = Math.Min(a.End.X, b.End.X) - Math.Max(a.Position.X, b.Position.X);
        if (overlapY > 0)
        {
            var gapX = Math.Max(a.Position.X, b.Position.X) - Math.Min(a.End.X, b.End.X);
            if (gapX >= 0)
            {
                minGapX = Math.Min(minGapX, gapX);
            }
        }

        if (overlapX > 0)
        {
            var gapY = Math.Max(a.Position.Y, b.Position.Y) - Math.Min(a.End.Y, b.End.Y);
            if (gapY >= 0)
            {
                minGapY = Math.Min(minGapY, gapY);
            }
        }
    }
}
