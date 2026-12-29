using System.Text;
using System.Text.RegularExpressions;
using Godot;

namespace BastionDuel.Game;

/// <summary>One label/value row in the floating hover HUD.</summary>
public sealed record HudRow(string Label, string Value, Color? ValueColor = null);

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
    Texture2D? Icon = null)
{
    public string Signature
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append(Title).Append('|').Append(Subtitle).Append('|')
                .Append(Emblem).Append('|').Append(Icon?.GetRid().Id ?? 0UL).Append('|')
                .Append(Accent.ToHtml(true)).Append('|')
                .Append(Width).Append('|').Append(PlaceRight).Append('|').Append(PlaceLeft).Append('|').Append(Footer);
            foreach (var row in Rows)
            {
                builder.Append('\u001f').Append(row.Label).Append('\u001e').Append(row.Value);
                if (row.ValueColor is Color vc)
                {
                    builder.Append('\u001c').Append(vc.ToHtml(true));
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
            return $"{Emblem}|{hasIcon}|{iconId}|{Accent.ToHtml(true)}|{Rows.Count}|{Sections.Count}|{(hasFooter ? 1 : 0)}";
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
    private const string GoldHex = "#ffd95c";
    private const string LumberHex = "#7ef7b8";
    private const string TimeHex = "#7de2ff";
    private const string PercentHex = "#ffb86c";
    private const string GoodHex = "#78e69a";
    private const string WarnHex = "#ff8a7a";
    private const string AllyHex = "#73c2ff";
    private const string TechHex = "#d8b4fe";

    private static readonly Regex TokenRegex = new(
        @"(?<gold>[+-]?\d+(?:\.\d+)?\s*金(?:/(?:跳|\d+秒))?)" +
        @"|(?<lumber>[+-]?\d+(?:\.\d+)?\s*木)" +
        @"|(?<pct>[+-]?\d+(?:\.\d+)?%|[×x]\d+(?:\.\d+)?)" +
        @"|(?<time>\d+(?:\.\d+)?\s*(?:秒|s)(?![A-Za-z]))" +
        @"|(?<warn>金币不足|木材不足|食物不足|条件未满足|未满足|已暂停出兵|已暂停|被冻结|已摧毁|已满|不可|暂停|敌方|警告|缺\s*\d+|关闭|关\s*·|锁定)" +
        @"|(?<good>已免研究解锁|全兵种免研究|已解锁|可建造|可升级|可研究|可兑换|可打开|自动出兵|已完成|开启|开\s*·|推荐)" +
        @"|(?<tech>科技\s*[0-3](?:/3)?\s*级?|传说|传奇|核弹发射器)" +
        @"|(?<ally>我方)",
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
    private const float BadgeSize = 46f;
    private const float HeaderSep = 11f;
    private const float RowLabelWidth = 78f;
    private const float RowSep = 8f;
    private const float RowListSep = 4f;
    private const float SectionPadX = 11f;
    private const float SectionPadY = 8f;
    private const float SectionAccentBarW = 3f;
    private const float SectionSep = 3f;
    private const int TitleFontSize = 22;
    private const int SubtitleFontSize = 14;
    private const int RowFontSize = 15;
    private const int SectionHeadingFontSize = 14;
    private const int SectionBodyFontSize = 14;
    private const int FooterFontSize = 13;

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
        ZIndex = 100;
    }

    public void ShowContent(
        HoverHudContent content,
        Rect2 anchorRect,
        float viewportWidth,
        float viewportHeight)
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
        var maxY = Mathf.Max(edge, viewportHeight - height - edge);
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

    private float MeasureRichHeight(string plainText, float colWidth, int fontSize, int lineSpacing)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return 0f;
        }

        var font = GetThemeDefaultFont();
        var safeWidth = MathF.Max(48f, colWidth - 2f);
        var raw = font.GetMultilineStringSize(plainText, HorizontalAlignment.Left, safeWidth, fontSize);
        var singleLineH = MathF.Max(fontSize * 1.25f, font.GetHeight(fontSize));
        var lineCount = Math.Max(1, (int)MathF.Ceiling(raw.Y / MathF.Max(1f, singleLineH) - 0.08f));
        return raw.Y + Math.Max(0, lineCount - 1) * lineSpacing + 4f;
    }

    private float MeasureCardHeight(HoverHudContent content, float width)
    {
        var innerW = MathF.Max(140f, width - PanelPadX * 2f);
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep);
        var rowValueW = MathF.Max(90f, innerW - RowLabelWidth - RowSep);
        var sectionBodyW = MathF.Max(90f, innerW - SectionPadX * 2f - SectionAccentBarW - 8f);

        var titleH = MeasureRichHeight(content.Title, titleColW, TitleFontSize, 0);
        var subtitleH = MeasureRichHeight(content.Subtitle, titleColW, SubtitleFontSize, 2);
        var headerH = MathF.Max(BadgeSize, titleH + 2f + subtitleH);

        var total = PanelPadY * 2f + headerH;

        if (content.Rows.Count > 0)
        {
            // Separator + Rows VBox
            total += RootSep + 1f + RootSep;
            for (var i = 0; i < content.Rows.Count; i++)
            {
                if (i > 0)
                {
                    total += RowListSep;
                }

                var labelH = MeasureRichHeight(content.Rows[i].Label, RowLabelWidth, RowFontSize, 0);
                var valH = MeasureRichHeight(content.Rows[i].Value, rowValueW, RowFontSize, 2);
                total += MathF.Max(labelH, valH);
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
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep);
        var rowValueW = MathF.Max(90f, innerW - RowLabelWidth - RowSep);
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
        var titleColW = MathF.Max(90f, innerW - BadgeSize - HeaderSep);
        var rowValueW = MathF.Max(90f, innerW - RowLabelWidth - RowSep);
        var sectionBodyW = MathF.Max(90f, innerW - SectionPadX * 2f - SectionAccentBarW - 8f);

        var box = new StyleBoxFlat
        {
            BgColor = Color.FromHtml("#0b1623"),
            BorderColor = content.Accent.Darkened(0.24f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            ContentMarginLeft = PanelPadX,
            ContentMarginRight = PanelPadX,
            ContentMarginTop = PanelPadY,
            ContentMarginBottom = PanelPadY,
            ShadowColor = new Color(0f, 0f, 0f, 0.48f),
            ShadowSize = 10,
            ShadowOffset = new Vector2(0, 4),
        };
        AddThemeStyleboxOverride("panel", box);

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
        var badgeBox = new StyleBoxFlat
        {
            BgColor = content.Accent.Darkened(0.68f),
            BorderColor = content.Accent.Darkened(0.08f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 9,
            CornerRadiusTopRight = 9,
            CornerRadiusBottomLeft = 9,
            CornerRadiusBottomRight = 9,
            ContentMarginLeft = 3,
            ContentMarginRight = 3,
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };
        badge.AddThemeStyleboxOverride("panel", badgeBox);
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
                22,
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
        _title = UiKit.CreateLabel("HudTitle", content.Title, TitleFontSize, UiPalette.BrightText);
        titles.AddChild(_title);
        _subtitle = CreateRichNode("HudSubtitle", content.Subtitle, UiPalette.SoftText, titleColW, SubtitleFontSize, 2);
        titles.AddChild(_subtitle);
        header.AddChild(titles);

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
                var label = UiKit.CreateLabel("RowLabel", row.Label, RowFontSize, Color.FromHtml("#8aa6be"));
                label.CustomMinimumSize = new Vector2(RowLabelWidth, 0);
                label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                line.AddChild(label);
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

            _content.AddChild(rows);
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
                var secBox = new StyleBoxFlat
                {
                    BgColor = Color.FromHtml("#102131"),
                    BorderColor = secAccent.Darkened(0.55f),
                    BorderWidthLeft = 1,
                    BorderWidthTop = 1,
                    BorderWidthRight = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = 8,
                    CornerRadiusTopRight = 8,
                    CornerRadiusBottomLeft = 8,
                    CornerRadiusBottomRight = 8,
                    ContentMarginLeft = SectionPadX,
                    ContentMarginRight = SectionPadX,
                    ContentMarginTop = SectionPadY,
                    ContentMarginBottom = SectionPadY,
                };
                secPanel.AddThemeStyleboxOverride("panel", secBox);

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

    private static ColorRect MakeSeparator() => new()
    {
        Name = "Separator",
        Color = Color.FromHtml("#253e54"),
        CustomMinimumSize = new Vector2(0, 1),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
}
