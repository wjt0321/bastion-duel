using System.Text;
using Godot;

namespace BastionDuel.Game;

/// <summary>One label/value row in the floating hover HUD.</summary>
public sealed record HudRow(string Label, string Value);

/// <summary>One heading + wrapped body block in the floating hover HUD.</summary>
public sealed record HudSection(string Heading, string Body);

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
    bool PlaceLeft = false)
{
    public string Signature
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append(Title).Append('|').Append(Subtitle).Append('|')
                .Append(Emblem).Append('|').Append(Accent.ToHtml(true)).Append('|')
                .Append(Width).Append('|').Append(PlaceRight).Append('|').Append(PlaceLeft).Append('|').Append(Footer);
            foreach (var row in Rows)
            {
                builder.Append('\u001f').Append(row.Label).Append('\u001e').Append(row.Value);
            }

            foreach (var section in Sections)
            {
                builder.Append('\u001d').Append(section.Heading).Append('\u001e').Append(section.Body);
            }

            return builder.ToString();
        }
    }
}

/// <summary>
/// Floating detail panel shown while hovering a compact menu or bottom-bar
/// cell. It never accepts mouse input, renders above the other layers, and is
/// rebuilt only when the content signature actually changes.
/// </summary>
public partial class HoverHud : PanelContainer
{
    private VBoxContainer? _content;
    private Label? _title;
    private Label? _subtitle;
    private string _signature = string.Empty;

    public string CurrentTitle => _title?.Text ?? string.Empty;
    public string CurrentSubtitle => _subtitle?.Text ?? string.Empty;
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
        var signature = content.Signature;
        if (_content is null || signature != _signature)
        {
            Rebuild(content);
            _signature = signature;
        }

        Visible = true;
        const float gap = 12f;
        const float edge = 16f;
        var width = content.Width;
        if (content.PlaceLeft)
        {
            // Fit inside the space left of the card anchor so the clamped HUD
            // never spills over the menu card (ten-race menu card starts at x≈437).
            var maxLeftWidth = Mathf.Max(200f, anchorRect.Position.X - gap - edge);
            width = Mathf.Min(width, maxLeftWidth);
        }
        else if (content.PlaceRight)
        {
            // Mirror constraint on the right side of the card anchor.
            var maxRightWidth = Mathf.Max(200f, viewportWidth - edge - (anchorRect.End.X + gap));
            width = Mathf.Min(width, maxRightWidth);
        }

        CustomMinimumSize = new Vector2(width, 0);
        Size = new Vector2(width, 10);
        var minimum = GetCombinedMinimumSize();
        var height = Mathf.Clamp(minimum.Y, 84f, Mathf.Max(84f, viewportHeight - 32f));
        Size = new Vector2(width, height);

        float x;
        float y;
        var maxX = Mathf.Max(edge, viewportWidth - width - edge);
        var maxY = Mathf.Max(edge, viewportHeight - height - edge);
        if (content.PlaceLeft)
        {
            // Menu cells on the left half dock their HUD to the left side of
            // the menu card, keeping the card text unobstructed.
            x = anchorRect.Position.X - gap - width;
            y = anchorRect.Position.Y;
        }
        else if (content.PlaceRight)
        {
            // Menu cells on the right half dock their HUD to the right side
            // of the menu card; clamp to the screen edge if space is tight.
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

    private void Rebuild(HoverHudContent content)
    {
        if (_content is not null)
        {
            RemoveChild(_content);
            _content.QueueFree();
            _content = null;
        }

        var box = UiKit.MakePanelBox(content.Accent.Darkened(0.30f), 2, 16, "#0c1825");
        box.CornerRadiusTopLeft = 12;
        box.CornerRadiusTopRight = 12;
        box.CornerRadiusBottomLeft = 12;
        box.CornerRadiusBottomRight = 12;
        box.ShadowColor = new Color(0f, 0f, 0f, 0.45f);
        box.ShadowSize = 10;
        box.ShadowOffset = new Vector2(0, 4);
        AddThemeStyleboxOverride("panel", box);

        _content = new VBoxContainer
        {
            Name = "HudContent",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _content.AddThemeConstantOverride("separation", 7);
        AddChild(_content);

        var header = new HBoxContainer
        {
            Name = "Header",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        header.AddThemeConstantOverride("separation", 11);
        _content.AddChild(header);

        var badge = new PanelContainer
        {
            Name = "EmblemBadge",
            CustomMinimumSize = new Vector2(46, 46),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var badgeBox = new StyleBoxFlat
        {
            BgColor = content.Accent.Darkened(0.62f),
            BorderColor = content.Accent.Darkened(0.10f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 9,
            CornerRadiusTopRight = 9,
            CornerRadiusBottomLeft = 9,
            CornerRadiusBottomRight = 9,
            ContentMarginLeft = 0,
            ContentMarginRight = 0,
            ContentMarginTop = 0,
            ContentMarginBottom = 0,
        };
        badge.AddThemeStyleboxOverride("panel", badgeBox);
        var emblem = UiKit.CreateLabel(
            "Emblem",
            content.Emblem,
            24,
            content.Accent.Lightened(0.36f),
            center: true);
        emblem.VerticalAlignment = VerticalAlignment.Center;
        badge.AddChild(emblem);
        header.AddChild(badge);

        var titles = new VBoxContainer
        {
            Name = "Titles",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        titles.AddThemeConstantOverride("separation", 1);
        _title = UiKit.CreateLabel("HudTitle", content.Title, 24, UiPalette.BrightText);
        titles.AddChild(_title);
        _subtitle = UiKit.CreateLabel("HudSubtitle", content.Subtitle, 15, UiPalette.SoftText, wrap: true);
        _subtitle.AddThemeConstantOverride("line_spacing", 2);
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
            rows.AddThemeConstantOverride("separation", 3);
            foreach (var row in content.Rows)
            {
                var line = new HBoxContainer
                {
                    Name = "Row",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                line.AddThemeConstantOverride("separation", 8);
                var label = UiKit.CreateLabel("RowLabel", row.Label, 15, UiPalette.DimText);
                label.CustomMinimumSize = new Vector2(74, 0);
                line.AddChild(label);
                var value = UiKit.CreateLabel("RowValue", row.Value, 15, UiPalette.BrightText, wrap: true);
                value.AddThemeConstantOverride("line_spacing", 2);
                line.AddChild(value);
                rows.AddChild(line);
            }

            _content.AddChild(rows);
        }

        if (content.Sections.Count > 0)
        {
            _content.AddChild(MakeSeparator());
            foreach (var section in content.Sections)
            {
                var block = new VBoxContainer
                {
                    Name = "Section",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                block.AddThemeConstantOverride("separation", 2);
                block.AddChild(UiKit.CreateLabel(
                    "SectionHeading",
                    section.Heading,
                    15,
                    content.Accent.Lightened(0.25f)));
                var body = UiKit.CreateLabel("SectionBody", section.Body, 15, UiPalette.BrightText, wrap: true);
                body.AddThemeConstantOverride("line_spacing", 3);
                block.AddChild(body);
                _content.AddChild(block);
            }
        }

        if (!string.IsNullOrWhiteSpace(content.Footer))
        {
            var footer = UiKit.CreateLabel("HudFooter", content.Footer, 13, UiPalette.DimText, wrap: true);
            _content.AddChild(footer);
        }
    }

    private static ColorRect MakeSeparator() => new()
    {
        Name = "Separator",
        Color = Color.FromHtml("#294257"),
        CustomMinimumSize = new Vector2(0, 1),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
}
