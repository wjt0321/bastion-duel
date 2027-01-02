using System.Text;
using System.Text.RegularExpressions;
using BastionDuel.Core.Ui;
using Godot;

namespace BastionDuel.Game;

/// <summary>One label/value row in the floating hover HUD.</summary>
public sealed record HudRow(string Label, string Value, Color? ValueColor = null);

/// <summary>One icon-backed runtime buff/debuff pill in the floating hover HUD.</summary>
public sealed record HudStatusChip(string IconKey, string Label, bool IsPositive, string? Detail = null);

/// <summary>One structured icon-backed skill/passive entry in the floating hover HUD.</summary>
public sealed record HudSkillItem(string IconKey, string Name, string Summary, Color? Accent = null);

/// <summary>One heading + wrapped body block in the floating hover HUD.</summary>
public sealed record HudSection(string Heading, string Body, Color? AccentOverride = null);

/// <summary>Serializable description of one floating hover HUD card.</summary>
public sealed record HoverHudContent(
    string Title,
    string Subtitle,
    string Emblem,
    Color Accent,
    IReadOnlyList<HudRow> Rows,
    IReadOnlyList<HudSection> Sections,
    string Footer = "",
    float Width = 500f,
    bool PlaceRight = false,
    bool PlaceLeft = false,
    Texture2D? Icon = null,
    IReadOnlyList<HudStatusChip>? StatusChips = null,
    IReadOnlyList<HudSkillItem>? SkillItems = null,
    Texture2D? Portrait = null,
    string? StatusTag = null,
    Color? StatusTagColor = null)
{
    public string Signature
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append(Title).Append('|').Append(Subtitle).Append('|')
                .Append(Emblem).Append('|').Append(Icon?.GetRid().Id ?? 0UL).Append('|')
                .Append(Accent.ToHtml(true)).Append('|')
                .Append(Width).Append('|').Append(PlaceRight).Append('|').Append(PlaceLeft).Append('|').Append(Footer)
                .Append('|').Append(Portrait?.GetRid().Id ?? 0UL)
                .Append('|').Append(StatusTag ?? string.Empty)
                .Append('|').Append(StatusTagColor?.ToHtml(true) ?? string.Empty);
            foreach (var row in Rows)
            {
                builder.Append('\u001f').Append(row.Label).Append('\u001e').Append(row.Value);
                if (row.ValueColor is Color vc)
                {
                    builder.Append('\u001c').Append(vc.ToHtml(true));
                }
            }

            if (StatusChips is { Count: > 0 })
            {
                foreach (var chip in StatusChips)
                {
                    builder.Append('\u001b').Append(chip.IconKey).Append(':').Append(chip.Label)
                        .Append(':').Append(chip.IsPositive ? '1' : '0').Append(':').Append(chip.Detail ?? string.Empty);
                }
            }

            if (SkillItems is { Count: > 0 })
            {
                foreach (var sk in SkillItems)
                {
                    builder.Append('\u001a').Append(sk.IconKey).Append(':').Append(sk.Name).Append(':').Append(sk.Summary);
                }
            }

            foreach (var section in Sections)
            {
                builder.Append('\u001d').Append(section.Heading).Append('\u001e').Append(section.Body);
                if (section.AccentOverride is Color ac)
                {
                    builder.Append('\u001c').Append(ac.ToHtml(true));
                }
            }

            return builder.ToString();
        }
    }

    public string LayoutKey
    {
        get
        {
            var hasFooter = !string.IsNullOrWhiteSpace(Footer);
            var hasIcon = Icon is not null ? 1 : 0;
            var iconId = Icon?.GetRid().Id ?? 0UL;
            var chipCount = StatusChips?.Count ?? 0;
            var skillCount = SkillItems?.Count ?? 0;
            var portraitId = Portrait?.GetRid().Id ?? 0UL;
            var tag = string.IsNullOrWhiteSpace(StatusTag) ? 0 : 1;
            return $"{Emblem}|{hasIcon}|{iconId}|{Accent.ToHtml(true)}|{Rows.Count}|{chipCount}|{skillCount}|{Sections.Count}|{(hasFooter ? 1 : 0)}|{portraitId}|{tag}";
        }
    }
}

/// <summary>
/// Single-pass semantic BBCode highlighter for HoverHud values and sections.
/// Escapes literal brackets first and colors numbers, currencies, timers, and
/// gameplay states without nested tag collisions.
/// </summary>
internal static class HoverTextFormatter
{
    private static readonly string GoldHex = "#" + UiPalette.StatGold.ToHtml(false);
    private static readonly string LumberHex = "#" + UiPalette.StatLumber.ToHtml(false);
    private static readonly string TimeHex = "#" + UiPalette.StatTime.ToHtml(false);
    private static readonly string PercentHex = "#" + UiPalette.StatPercent.ToHtml(false);
    private static readonly string GoodHex = "#" + UiPalette.StatGood.ToHtml(false);
    private static readonly string WarnHex = "#" + UiPalette.StatWarn.ToHtml(false);
    private static readonly string AllyHex = "#" + UiPalette.StatAlly.ToHtml(false);
    private static readonly string TechHex = "#" + UiPalette.StatTech.ToHtml(false);
    private static readonly string HpHex = "#" + UiPalette.StatHp.ToHtml(false);
    private static readonly string ManaHex = "#" + UiPalette.StatMana.ToHtml(false);
    private static readonly string ArmorHex = "#" + UiPalette.StatArmor.ToHtml(false);
    private static readonly string AttackHex = "#" + UiPalette.StatAttack.ToHtml(false);
    private static readonly string ControlHex = "#" + UiPalette.StatControl.ToHtml(false);

    private static readonly Regex TokenRegex = new(
        @"(?<gold>[+-]?\d+(?:\.\d+)?\s*金(?:/(?:跳|\d+秒))?|金\s*\d+)" +
        @"|(?<lumber>[+-]?\d+(?:\.\d+)?\s*木|木\s*\d+)" +
        @"|(?<hp>HP\s*\d+(?:\.\d+)?(?:\s*/\s*\d+(?:\.\d+)?)?|生命\s*\d+(?:\.\d+)?(?:\s*/\s*\d+(?:\.\d+)?)?|[+-]\d+(?:\.\d+)?\s*(?:血|生命|HP)|回复\s*\d+(?:\.\d+)?\s*(?:生命|血))" +
        @"|(?<mana>法力\s*\d+(?:\.\d+)?(?:\s*/\s*\d+(?:\.\d+)?)?|[+-]?\d+(?:\.\d+)?\s*蓝|回蓝|法力恢复)" +
        @"|(?<armor>护甲\s*[+-]?\d+(?:\.\d+)?|[+-]\d+(?:\.\d+)?\s*甲|轻甲|中甲|重甲|城甲|普通甲|英雄甲|神圣甲|无甲|蓝盾|红盾|硬壳|护盾)" +
        @"|(?<attack>(?:平均|每击|每秒|每波)?\s*\d+(?:-\d+)?(?:\.\d+)?\s*(?:DPS|法伤|伤害|伤)|DPS|穿刺|攻城|混乱|魔法|法术|暴击|重击|分裂|溅射|扩散|吸血|闪避|攻击)" +
        @"|(?<control>冰冻|冻结|定身|眩晕|减速|变羊|沉睡|诱捕|沉默|剧毒|毒素|燃烧|灼烧|腐朽|妖术|狂暴)" +
        @"|(?<pct>[+-]?\d+(?:\.\d+)?%|[×x]\d+(?:\.\d+)?)" +
        @"|(?<time>(?:射程\s*(?:近战\s*)?\d+|移速\s*\d+|范围\s*\d+|半径\s*\d+|周期\s*\d+(?:\.\d+)?\s*秒|\d+(?:\.\d+)?\s*(?:秒|s)(?![A-Za-z])|近战|远程|空中单位|地面单位|飞行|专职防空|仅对空|空地兼顾|仅对地|空地))" +
        @"|(?<warn>金币不足|木材不足|食物不足|条件未满足|未满足|已暂停出兵|已暂停|被冻结|已摧毁|已满|不可|暂停|敌方|警告|缺\s*\d+|还差\s*\d+|关闭|关\s*·|锁定|库存不足)" +
        @"|(?<good>已免研究解锁|全兵种免研究|已解锁|可建造|可升级|可研究|可兑换|可打开|自动出兵|已完成|生效中|已生效|已拥有|免费释放|开启|开\s*·|推荐)" +
        @"|(?<tech>科技\s*[0-3](?:/3)?\s*级?|传说|传奇|核弹发射器|★{1,3}[AB]?)" +
        @"|(?<ally>我方|友方|友军)",
        RegexOptions.Compiled);

    public static string ToBbcode(string text, Color? baseColor = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        // Escape literal '[' via Godot BBCode [lb] (standalone ']' renders literally;
        // chaining .Replace("]", ...) would corrupt the ']' inside "[lb]").
        var escaped = text.Replace("[", "[lb]");
        var highlighted = TokenRegex.Replace(escaped, match =>
        {
            string color;
            if (match.Groups["gold"].Success) color = GoldHex;
            else if (match.Groups["lumber"].Success) color = LumberHex;
            else if (match.Groups["hp"].Success) color = HpHex;
            else if (match.Groups["mana"].Success) color = ManaHex;
            else if (match.Groups["armor"].Success) color = ArmorHex;
            else if (match.Groups["attack"].Success) color = AttackHex;
            else if (match.Groups["control"].Success) color = ControlHex;
            else if (match.Groups["pct"].Success) color = PercentHex;
            else if (match.Groups["time"].Success) color = TimeHex;
            else if (match.Groups["warn"].Success) color = WarnHex;
            else if (match.Groups["good"].Success) color = GoodHex;
            else if (match.Groups["tech"].Success) color = TechHex;
            else color = AllyHex;

            return $"[color={color}]{match.Value}[/color]";
        });

        if (baseColor is Color c)
        {
            return $"[color=#{c.ToHtml(false)}]{highlighted}[/color]";
        }

        return highlighted;
    }
}

/// <summary>
/// Floating detail panel shown while hovering a compact menu, bottom-bar cell,
/// or battlefield entity. It never accepts mouse input, renders above the
/// other layers, pre-measures exact wrapped heights synchronously so Frame 0
/// never stretches or snaps, and updates text in-place when structure matches.
/// </summary>
public partial class HoverHud : PanelContainer
{
    private const float PanelPadX = 14f;
    private const float PanelPadY = 12f;
    private const float RootSep = 7f;
    private const float BadgeSize = 54f;
    private const float HeaderSep = 11f;
    private const float RowIconSize = 16f;
    private const float RowIconGap = 5f;
    private const float RowLabelWidth = 52f;
    private const float RowLeftColWidth = RowIconSize + RowIconGap + RowLabelWidth;
    private const float RowSep = 8f;
    private const float RowListSep = 4f;
    private const float SectionPadX = 11f;
    private const float SectionPadY = 8f;
    private const float SectionAccentBarW = 3f;
    private const float SectionSep = 3f;
    private const int TitleFontSize = 21;
    private const int SubtitleFontSize = 12;
    private const int RowLabelFontSize = 12;
    private const int RowFontSize = 14;
    private const int SectionHeadingFontSize = 14;
    private const int SectionBodyFontSize = 14;
    private const int FooterFontSize = 12;
    private const float PortraitSize = 118f;
    private const float PortraitGap = 10f;

    private VBoxContainer? _content;
    private Label? _emblemLabel;
    private TextureRect? _iconRect;
    private Label? _title;
    private RichTextLabel? _subtitle;
    private RichTextLabel? _footerLabel;
    private readonly List<(Label LabelNode, RichTextLabel ValueNode)> _rowNodes = new();
    private readonly List<(Label HeadingNode, RichTextLabel BodyNode)> _sectionNodes = new();
    private string _currentTitle = string.Empty;
    private string _currentSubtitle = string.Empty;
    private string _signature = string.Empty;
    private string _layoutKey = string.Empty;
    private float _cachedWidth = -1f;
    private float _cachedHeight = 84f;

    public string CurrentTitle => _currentTitle;
    public string CurrentSubtitle => _currentSubtitle;
    public bool HasContent => Visible && _content is not null && !string.IsNullOrEmpty(_signature);

    public override void _Ready()
    {
        Name = "HoverHud";
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        ZIndex = HudOverlayPolicy.HoverHudZIndex;
    }

    public void ShowContent(
        HoverHudContent content,
        Rect2 anchorRect,
        float viewportWidth,
        float viewportHeight,
        float maxBottomY = float.MaxValue)
    {
        const float gap = 12f;
        const float edge = 16f;
        var width = content.Width;
        if (content.PlaceLeft)
        {
            var maxLeftWidth = Mathf.Max(220f, anchorRect.Position.X - gap - edge);
            width = Mathf.Min(width, maxLeftWidth);
        }
        else if (content.PlaceRight)
        {
            var maxRightWidth = Mathf.Max(220f, viewportWidth - edge - (anchorRect.End.X + gap));
            width = Mathf.Min(width, maxRightWidth);
        }

        var maxViewportHeight = Mathf.Max(84f, viewportHeight - 32f);
        var signature = content.Signature;
        var layoutKey = content.LayoutKey;
        var widthChanged = Mathf.Abs(width - _cachedWidth) > 0.5f;

        if (_content is null || layoutKey != _layoutKey || widthChanged)
        {
            Rebuild(content, width);
            _layoutKey = layoutKey;
            _signature = signature;
            _cachedWidth = width;
            _currentTitle = content.Title;
            _currentSubtitle = content.Subtitle;
            _cachedHeight = Mathf.Clamp(MeasureCardHeight(content, width), 84f, maxViewportHeight);
            CustomMinimumSize = new Vector2(width, _cachedHeight);
            Size = new Vector2(width, _cachedHeight);
        }
        else if (signature != _signature)
        {
            UpdateTextInPlace(content, width);
            _signature = signature;
            _currentTitle = content.Title;
            _currentSubtitle = content.Subtitle;
            var measuredHeight = Mathf.Clamp(MeasureCardHeight(content, width), 84f, maxViewportHeight);
            if (Mathf.Abs(measuredHeight - _cachedHeight) > 4f)
            {
                _cachedHeight = measuredHeight;
                CustomMinimumSize = new Vector2(width, _cachedHeight);
                Size = new Vector2(width, _cachedHeight);
            }
        }

        Visible = true;
        var height = _cachedHeight;

        float x;
        float y;
        var maxX = Mathf.Max(edge, viewportWidth - width - edge);
        var maxY = Mathf.Max(edge, Mathf.Min(viewportHeight - height - edge, maxBottomY - height));
        if (content.PlaceLeft)
        {
            x = anchorRect.Position.X - gap - width;
            y = anchorRect.Position.Y;
        }
        else if (content.PlaceRight)
        {
            x = anchorRect.End.X + gap;
            y = anchorRect.Position.Y;
            if (x > maxX)
            {
                x = maxX;
            }
        }
        else
        {
            x = anchorRect.Position.X + anchorRect.Size.X * 0.5f - width * 0.5f;
            y = anchorRect.Position.Y - height - gap;
            if (y < edge)
            {
                y = anchorRect.End.Y + gap;
            }
        }

        x = Mathf.Clamp(x, edge, maxX);
        y = Mathf.Clamp(y, edge, maxY);

        // 87.4.3: never cover the hovered target; after clamping try the other sides in order.
        if (new Rect2(x, y, width, height).Intersects(anchorRect))
        {
            var candidates = new[]
            {
                new Vector2(x, anchorRect.Position.Y - height - gap),
                new Vector2(x, anchorRect.End.Y + gap),
                new Vector2(anchorRect.Position.X - width - gap, y),
                new Vector2(anchorRect.End.X + gap, y),
            };
            foreach (var candidate in candidates)
            {
                var cx = Mathf.Clamp(candidate.X, edge, maxX);
                var cy = Mathf.Clamp(candidate.Y, edge, maxY);
                if (!new Rect2(cx, cy, width, height).Intersects(anchorRect))
                {
                    x = cx;
                    y = cy;
                    break;
                }
            }
        }

        Position = new Vector2(x, y);
    }

    public void Dismiss()
    {
        if (!Visible)
        {
            return;
        }

        Visible = false;
    }

    public override void _Process(double delta)
    {
        // Nothing to advance; positioning is refreshed by Main while hovered.
    }

    /// <summary>87.4.3: width taken by the 118px portrait block left of the rows (0 when absent).</summary>
    private static float PortraitColumnWidth(HoverHudContent content) =>
        content.Portrait is null ? 0f : PortraitSize + PortraitGap;

    private float StatusTagWidth(HoverHudContent content)
    {
        if (string.IsNullOrWhiteSpace(content.StatusTag))
        {
            return 0f;
        }

        var font = GetThemeDefaultFont();
        return font.GetStringSize(content.StatusTag, HorizontalAlignment.Left, -1, 12).X + 16f + HeaderSep;
    }

    private float MeasureRichHeight(string plainText, float colWidth, int fontSize, int lineSpacing, Font? measureFont = null)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return 0f;
        }

        var font = measureFont ?? GetThemeDefaultFont();
        var safeWidth = MathF.Max(48f, colWidth - 2f);
        var raw = font.GetMultilineStringSize(plainText, HorizontalAlignment.Left, safeWidth, fontSize);
        var singleLineH = MathF.Max(fontSize * 1.25f, font.GetHeight(fontSize));
        var lineCount = Math.Max(1, (int)MathF.Ceiling(raw.Y / MathF.Max(1f, singleLineH) - 0.08f));
        return raw.Y + Math.Max(0, lineCount - 1) * lineSpacing + 4f;
    }

    private float MeasureCardHeight(HoverHudContent content, float width)
    {
        var innerW = MathF.Max(140f, width - PanelPadX * 2f);
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep - StatusTagWidth(content));
        var rowValueW = MathF.Max(90f, innerW - PortraitColumnWidth(content) - RowLeftColWidth - RowSep);
        var sectionBodyW = MathF.Max(90f, innerW - SectionPadX * 2f - SectionAccentBarW - 8f);

        var titleH = MeasureRichHeight(content.Title, titleColW, TitleFontSize, 0, UiKit.TitleFont);
        var subtitleH = MeasureRichHeight(content.Subtitle, titleColW, SubtitleFontSize, 2);
        var headerH = MathF.Max(BadgeSize, titleH + 2f + subtitleH);

        var total = PanelPadY * 2f + headerH;

        if (content.Rows.Count > 0)
        {
            // Separator + Rows VBox (87.4.3: the 118px portrait block sits left of the rows).
            total += RootSep + 1f + RootSep;
            var rowsHeight = 0f;
            for (var i = 0; i < content.Rows.Count; i++)
            {
                if (i > 0)
                {
                    rowsHeight += RowListSep;
                }

                var labelH = MeasureRichHeight(content.Rows[i].Label, RowLabelWidth, RowLabelFontSize, 0);
                var valH = MeasureRichHeight(content.Rows[i].Value, rowValueW, RowFontSize, 2);
                rowsHeight += MathF.Max(labelH, valH);
            }

            total += content.Portrait is null ? rowsHeight : MathF.Max(rowsHeight, PortraitSize);
        }

        if (content.StatusChips is { Count: > 0 } chips)
        {
            var pillRows = (chips.Count + 2) / 3;
            total += RootSep + 1f + RootSep + pillRows * 28f + Math.Max(0, pillRows - 1) * 4f;
        }

        if (content.SkillItems is { Count: > 0 } skills)
        {
            var skillTextW = MathF.Max(100f, innerW - SectionPadX * 2f - 26f);
            total += RootSep + 1f + RootSep + SectionPadY * 2f + 18f;
            for (var i = 0; i < skills.Count; i++)
            {
                if (i > 0)
                {
                    total += 5f;
                }

                var combined = string.IsNullOrWhiteSpace(skills[i].Name)
                    ? skills[i].Summary
                    : $"{skills[i].Name}：{skills[i].Summary}";
                total += MathF.Max(20f, MeasureRichHeight(combined, skillTextW, SectionBodyFontSize, 2));
            }
        }

        if (content.Sections.Count > 0)
        {
            total += RootSep + 1f;
            foreach (var section in content.Sections)
            {
                var headH = MeasureRichHeight(section.Heading, sectionBodyW, SectionHeadingFontSize, 0);
                var bodyH = MeasureRichHeight(section.Body, sectionBodyW, SectionBodyFontSize, 3);
                total += RootSep + SectionPadY * 2f + headH + SectionSep + bodyH;
            }
        }

        if (!string.IsNullOrWhiteSpace(content.Footer))
        {
            total += RootSep + MeasureRichHeight(content.Footer, innerW, FooterFontSize, 2);
        }

        // Small breathing margin so bottom descenders never clip.
        return MathF.Ceiling(total + 6f);
    }

    private void UpdateTextInPlace(HoverHudContent content, float width)
    {
        var innerW = MathF.Max(140f, width - PanelPadX * 2f);
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep - StatusTagWidth(content));
        var rowValueW = MathF.Max(90f, innerW - PortraitColumnWidth(content) - RowLeftColWidth - RowSep);
        var sectionBodyW = MathF.Max(90f, innerW - SectionPadX * 2f - SectionAccentBarW - 8f);

        if (_iconRect is not null && content.Icon is not null && _iconRect.Texture != content.Icon)
        {
            _iconRect.Texture = content.Icon;
        }

        if (_emblemLabel is not null && _emblemLabel.Text != content.Emblem)
        {
            _emblemLabel.Text = content.Emblem;
        }

        if (_title is not null && _title.Text != content.Title)
        {
            _title.Text = content.Title;
        }

        if (_subtitle is not null)
        {
            var subBb = HoverTextFormatter.ToBbcode(content.Subtitle, UiPalette.SoftText);
            if (_subtitle.Text != subBb)
            {
                SetRichText(_subtitle, subBb, content.Subtitle, titleColW, SubtitleFontSize, 2);
            }
        }

        for (var i = 0; i < content.Rows.Count && i < _rowNodes.Count; i++)
        {
            var row = content.Rows[i];
            var (labelNode, valueNode) = _rowNodes[i];
            if (labelNode.Text != row.Label)
            {
                labelNode.Text = row.Label;
            }

            var valBb = HoverTextFormatter.ToBbcode(row.Value, row.ValueColor ?? UiPalette.BrightText);
            if (valueNode.Text != valBb)
            {
                SetRichText(valueNode, valBb, row.Value, rowValueW, RowFontSize, 2);
            }
        }

        for (var i = 0; i < content.Sections.Count && i < _sectionNodes.Count; i++)
        {
            var section = content.Sections[i];
            var (headingNode, bodyNode) = _sectionNodes[i];
            if (headingNode.Text != section.Heading)
            {
                headingNode.Text = section.Heading;
            }

            var bodyBb = HoverTextFormatter.ToBbcode(section.Body, UiPalette.SoftText);
            if (bodyNode.Text != bodyBb)
            {
                SetRichText(bodyNode, bodyBb, section.Body, sectionBodyW, SectionBodyFontSize, 3);
            }
        }

        if (_footerLabel is not null)
        {
            var footBb = HoverTextFormatter.ToBbcode(content.Footer, UiPalette.DimText);
            if (_footerLabel.Text != footBb)
            {
                SetRichText(_footerLabel, footBb, content.Footer, innerW, FooterFontSize, 2);
            }
        }
    }

    private RichTextLabel CreateRichNode(
        string name,
        string plainText,
        Color baseColor,
        float colWidth,
        int fontSize,
        int lineSpacing)
    {
        var rtl = new RichTextLabel
        {
            Name = name,
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", baseColor);
        rtl.AddThemeConstantOverride("line_separation", lineSpacing);
        var bb = HoverTextFormatter.ToBbcode(plainText, baseColor);
        SetRichText(rtl, bb, plainText, colWidth, fontSize, lineSpacing);
        return rtl;
    }

    private void SetRichText(
        RichTextLabel rtl,
        string bbcode,
        string plainText,
        float colWidth,
        int fontSize,
        int lineSpacing)
    {
        var h = MeasureRichHeight(plainText, colWidth, fontSize, lineSpacing);
        rtl.CustomMinimumSize = new Vector2(colWidth, h);
        rtl.Size = new Vector2(colWidth, h);
        rtl.Text = bbcode;
    }

    private void Rebuild(HoverHudContent content, float width)
    {
        if (_content is not null)
        {
            RemoveChild(_content);
            _content.QueueFree();
            _content = null;
        }

        _emblemLabel = null;
        _iconRect = null;
        _title = null;
        _subtitle = null;
        _footerLabel = null;
        _rowNodes.Clear();
        _sectionNodes.Clear();

        var innerW = MathF.Max(140f, width - PanelPadX * 2f);
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep - StatusTagWidth(content));
        var rowValueW = MathF.Max(90f, innerW - PortraitColumnWidth(content) - RowLeftColWidth - RowSep);
        var sectionBodyW = MathF.Max(90f, innerW - SectionPadX * 2f - SectionAccentBarW - 8f);

        AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(PanelPadX, PanelPadY, 12, content.Accent.Darkened(0.24f)));

        _content = new VBoxContainer
        {
            Name = "HudContent",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _content.AddThemeConstantOverride("separation", (int)RootSep);
        AddChild(_content);

        var header = new HBoxContainer
        {
            Name = "Header",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        header.AddThemeConstantOverride("separation", (int)HeaderSep);
        _content.AddChild(header);

        var badge = new PanelContainer
        {
            Name = "EmblemBadge",
            CustomMinimumSize = new Vector2(BadgeSize, BadgeSize),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        badge.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(content.Accent.Darkened(0.68f), content.Accent.Darkened(0.08f), 2f, 9, 3f, 3f));
        if (content.Icon is not null)
        {
            _iconRect = new TextureRect
            {
                Name = "HudIcon",
                Texture = content.Icon,
                CustomMinimumSize = new Vector2(38, 38),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            badge.AddChild(_iconRect);
        }
        else
        {
            _emblemLabel = UiKit.CreateLabel(
                "Emblem",
                content.Emblem,
                21,
                content.Accent.Lightened(0.36f),
                center: true);
            _emblemLabel.VerticalAlignment = VerticalAlignment.Center;
            badge.AddChild(_emblemLabel);
        }
        header.AddChild(badge);

        var titles = new VBoxContainer
        {
            Name = "Titles",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        titles.AddThemeConstantOverride("separation", 2);
        _title = UiKit.CreateLabel("HudTitle", content.Title, TitleFontSize, UiPalette.BrightText, title: true);
        titles.AddChild(_title);
        _subtitle = CreateRichNode("HudSubtitle", content.Subtitle, UiPalette.SoftText, titleColW, SubtitleFontSize, 2);
        titles.AddChild(_subtitle);
        header.AddChild(titles);

        if (!string.IsNullOrWhiteSpace(content.StatusTag))
        {
            var tagColor = content.StatusTagColor ?? UiPalette.Ok;
            var tag = new PanelContainer
            {
                Name = "StatusTag",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            tag.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(tagColor.Darkened(0.72f), tagColor.Darkened(0.10f), 1f, 6, 8f, 3f));
            tag.AddChild(UiKit.CreateLabel("StatusTagLabel", content.StatusTag, 12, tagColor, center: true));
            header.AddChild(tag);
        }

        if (content.Rows.Count > 0)
        {
            _content.AddChild(MakeSeparator());
            var rows = new VBoxContainer
            {
                Name = "Rows",
                MouseFilter = MouseFilterEnum.Ignore,
            };
            rows.AddThemeConstantOverride("separation", (int)RowListSep);
            foreach (var row in content.Rows)
            {
                var line = new HBoxContainer
                {
                    Name = "Row",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                line.AddThemeConstantOverride("separation", (int)RowSep);

                var leftWrap = new HBoxContainer
                {
                    Name = "RowLeft",
                    CustomMinimumSize = new Vector2(RowLeftColWidth, 0),
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsVertical = SizeFlags.ShrinkBegin,
                };
                leftWrap.AddThemeConstantOverride("separation", (int)RowIconGap);

                var rowTex = PixelArtLibrary.GetUiIconThumb(RowIconKeyFor(row.Label), (int)RowIconSize);
                if (rowTex is not null)
                {
                    leftWrap.AddChild(new TextureRect
                    {
                        Name = "RowIcon",
                        Texture = rowTex,
                        CustomMinimumSize = new Vector2(RowIconSize, RowIconSize),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        TextureFilter = TextureFilterEnum.Nearest,
                        MouseFilter = MouseFilterEnum.Ignore,
                        SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    });
                }
                else
                {
                    leftWrap.AddChild(new Control
                    {
                        CustomMinimumSize = new Vector2(RowIconSize, RowIconSize),
                        MouseFilter = MouseFilterEnum.Ignore,
                    });
                }

                var label = UiKit.CreateLabel("RowLabel", row.Label, RowLabelFontSize, UiPalette.Ash);
                label.CustomMinimumSize = new Vector2(RowLabelWidth, 0);
                label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                leftWrap.AddChild(label);
                line.AddChild(leftWrap);

                var value = CreateRichNode(
                    "RowValue",
                    row.Value,
                    row.ValueColor ?? UiPalette.BrightText,
                    rowValueW,
                    RowFontSize,
                    2);
                line.AddChild(value);
                rows.AddChild(line);
                _rowNodes.Add((label, value));
            }

            if (content.Portrait is not null)
            {
                rows.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                var withPortrait = new HBoxContainer
                {
                    Name = "RowsWithPortrait",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                withPortrait.AddThemeConstantOverride("separation", (int)PortraitGap);
                withPortrait.AddChild(new TextureRect
                {
                    Name = "HudPortrait",
                    Texture = content.Portrait,
                    CustomMinimumSize = new Vector2(PortraitSize, PortraitSize),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = TextureFilterEnum.Linear,
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsVertical = SizeFlags.ShrinkBegin,
                });
                withPortrait.AddChild(rows);
                _content.AddChild(withPortrait);
            }
            else
            {
                _content.AddChild(rows);
            }
        }

        if (content.StatusChips is { Count: > 0 } statusChips)
        {
            _content.AddChild(MakeSeparator());
            var chipFlow = new HFlowContainer
            {
                Name = "StatusChips",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            chipFlow.AddThemeConstantOverride("h_separation", 6);
            chipFlow.AddThemeConstantOverride("v_separation", 5);

            foreach (var chip in statusChips)
            {
                var chipColor = chip.IsPositive ? UiPalette.Ok : UiPalette.ErrorText;
                var chipBg = chip.IsPositive ? UiPalette.PlayerBlue.Darkened(0.75f) : UiPalette.EnemyRed.Darkened(0.75f);
                var pill = new PanelContainer
                {
                    Name = "StatusPill",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                var chipBox = UiKit.MakeFlatBox(chipBg, chipColor.Darkened(0.18f), 1f, 6, 6f, 3f);
                chipBox.SetContentMargin(Side.Right, 7f);
                pill.AddThemeStyleboxOverride("panel", chipBox);

                var pillRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                pillRow.AddThemeConstantOverride("separation", 4);
                var iconTex = PixelArtLibrary.GetUiIconThumb(chip.IconKey, 16);
                if (iconTex is not null)
                {
                    pillRow.AddChild(new TextureRect
                    {
                        Texture = iconTex,
                        CustomMinimumSize = new Vector2(15, 15),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        TextureFilter = TextureFilterEnum.Nearest,
                        MouseFilter = MouseFilterEnum.Ignore,
                        SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    });
                }

                var chipText = string.IsNullOrWhiteSpace(chip.Detail) ? chip.Label : $"{chip.Label} {chip.Detail}";
                pillRow.AddChild(UiKit.CreateLabel("ChipText", chipText, 13, chipColor.Lightened(0.22f)));
                pill.AddChild(pillRow);
                chipFlow.AddChild(pill);
            }

            _content.AddChild(chipFlow);
        }

        if (content.SkillItems is { Count: > 0 } skillItems)
        {
            _content.AddChild(MakeSeparator());
            var skillPanel = new PanelContainer
            {
                Name = "SkillCard",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            skillPanel.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(UiPalette.SlateDeep, content.Accent.Darkened(0.55f), 1f, 8, SectionPadX, SectionPadY));

            var skillBox = new VBoxContainer
            {
                Name = "SkillList",
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            skillBox.AddThemeConstantOverride("separation", 5);
            skillBox.AddChild(UiKit.CreateLabel("SkillHeading", "被动与技能", SectionHeadingFontSize, content.Accent.Lightened(0.28f)));

            var skillTextW = MathF.Max(100f, innerW - SectionPadX * 2f - 26f);
            foreach (var sk in skillItems)
            {
                var line = new HBoxContainer
                {
                    Name = "SkillItem",
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                line.AddThemeConstantOverride("separation", 7);

                var skIcon = PixelArtLibrary.GetUiIconThumb(sk.IconKey, 18);
                if (skIcon is not null)
                {
                    line.AddChild(new TextureRect
                    {
                        Texture = skIcon,
                        CustomMinimumSize = new Vector2(18, 18),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        TextureFilter = TextureFilterEnum.Nearest,
                        MouseFilter = MouseFilterEnum.Ignore,
                        SizeFlagsVertical = SizeFlags.ShrinkBegin,
                    });
                }

                var plain = string.IsNullOrWhiteSpace(sk.Name) ? sk.Summary : $"{sk.Name}：{sk.Summary}";
                var rtl = CreateRichNode("SkillBody", plain, UiPalette.SoftText, skillTextW, SectionBodyFontSize, 2);
                line.AddChild(rtl);
                skillBox.AddChild(line);
            }

            skillPanel.AddChild(skillBox);
            _content.AddChild(skillPanel);
        }

        if (content.Sections.Count > 0)
        {
            _content.AddChild(MakeSeparator());
            foreach (var section in content.Sections)
            {
                var secAccent = section.AccentOverride ?? content.Accent;
                var secPanel = new PanelContainer
                {
                    Name = "SectionCard",
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                secPanel.AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(UiPalette.SlateDeep, secAccent.Darkened(0.55f), 1f, 8, SectionPadX, SectionPadY));

                var secRow = new HBoxContainer
                {
                    Name = "SectionRow",
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                secRow.AddThemeConstantOverride("separation", 8);
                secPanel.AddChild(secRow);

                secRow.AddChild(new ColorRect
                {
                    Name = "SectionBar",
                    Color = secAccent.Lightened(0.12f),
                    CustomMinimumSize = new Vector2(SectionAccentBarW, 0),
                    SizeFlagsVertical = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                });

                var block = new VBoxContainer
                {
                    Name = "Section",
                    MouseFilter = MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                block.AddThemeConstantOverride("separation", (int)SectionSep);
                var heading = UiKit.CreateLabel(
                    "SectionHeading",
                    section.Heading,
                    SectionHeadingFontSize,
                    secAccent.Lightened(0.28f));
                block.AddChild(heading);
                var body = CreateRichNode(
                    "SectionBody",
                    section.Body,
                    UiPalette.SoftText,
                    sectionBodyW,
                    SectionBodyFontSize,
                    3);
                block.AddChild(body);
                secRow.AddChild(block);

                _content.AddChild(secPanel);
                _sectionNodes.Add((heading, body));
            }
        }

        if (!string.IsNullOrWhiteSpace(content.Footer))
        {
            _footerLabel = CreateRichNode("HudFooter", content.Footer, UiPalette.DimText, innerW, FooterFontSize, 2);
            _content.AddChild(_footerLabel);
        }
    }

    private static string RowIconKeyFor(string label)
    {
        // 关键词只决定语义键；图标键统一由 UiIconSemantics 给出（§6.3）。
        if (label.Contains("生命") || label.Contains("HP")) return UiIconSemantics.IconKeyFor("hp");
        if (label.Contains("法力") || label.Contains("蓝")) return UiIconSemantics.IconKeyFor("mana");
        if (label.Contains("护甲")) return UiIconSemantics.IconKeyFor("armor");
        if (label.Contains("攻击")) return UiIconSemantics.IconKeyFor("attack");
        if (label.Contains("武器")) return UiIconSemantics.IconKeyFor("weapon");
        if (label.Contains("伤害")) return UiIconSemantics.IconKeyFor("damage");
        if (label.Contains("兵")) return UiIconSemantics.IconKeyFor("unit");
        if (label.Contains("造价") || label.Contains("经济") || label.Contains("收入") || label.Contains("资源") || label.Contains("金")) return UiIconSemantics.IconKeyFor("gold");
        if (label.Contains("木")) return UiIconSemantics.IconKeyFor("lumber");
        if (label.Contains("研究")) return UiIconSemantics.IconKeyFor("tech_research");
        if (label.Contains("科技") || label.Contains("前置")) return UiIconSemantics.IconKeyFor("tech_level");
        if (label.Contains("升级") || label.Contains("档位") || label.Contains("难度")) return UiIconSemantics.IconKeyFor("upgrade");
        if (label.Contains("人口") || label.Contains("食物") || label.Contains("槽位") || label.Contains("位次")) return UiIconSemantics.IconKeyFor("population");
        if (label.Contains("状态") || label.Contains("时间") || label.Contains("周期") || label.Contains("下一步")) return UiIconSemantics.IconKeyFor("timer");
        if (label.Contains("击杀")) return UiIconSemantics.IconKeyFor("kills");
        if (label.Contains("射程") || label.Contains("范围")) return UiIconSemantics.IconKeyFor("range");
        if (label.Contains("移速") || label.Contains("倍速")) return UiIconSemantics.IconKeyFor("speed");
        if (label.Contains("阵营") || label.Contains("模式") || label.Contains("条目") || label.Contains("选中")) return UiIconSemantics.IconKeyFor("faction");
        return UiIconSemantics.IconKeyFor(UiIconSemantics.MissingSemanticKey);
    }

    private static ColorRect MakeSeparator() => new()
    {
        Name = "Separator",
        Color = UiPalette.BrassLo,
        CustomMinimumSize = new Vector2(0, 1),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
}
