using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Compact button face: an icon placeholder badge plus a short title and one
/// short description line. The Button itself keeps its real Godot stylebox
/// and click handling (so the probes and colour families still work); all
/// child controls ignore the mouse so clicks and hover hit-testing reach the
/// Button underneath.
/// </summary>
public sealed class ButtonCell
{
    private static readonly Color DimmedTitle = Color.FromHtml("#92999f");
    private static readonly Color DimmedSubtitle = Color.FromHtml("#737a80");
    private static readonly Color DimmedIconBg = Color.FromHtml("#292c2f");

    private Color _accent;
    private readonly PanelContainer _iconPanel;
    private readonly Label _iconLabel;
    private TextureRect? _iconTextureRect;
    private readonly Label _titleLabel;
    private readonly Label _subtitleLabel;
    private bool _dimmed;
    private string? _iconKey;

    public Button Button { get; }

    /// <summary>True when the cell is displaying a real pixel texture instead of a text glyph.</summary>
    public bool HasPixelIcon => _iconTextureRect is { Visible: true, Texture: not null };

    private ButtonCell(
        Button button,
        Color accent,
        PanelContainer iconPanel,
        Label iconLabel,
        Label titleLabel,
        Label subtitleLabel)
    {
        Button = button;
        _accent = accent;
        _iconPanel = iconPanel;
        _iconLabel = iconLabel;
        _titleLabel = titleLabel;
        _subtitleLabel = subtitleLabel;
    }

    public static ButtonCell Attach(
        Button button,
        string emblem,
        Color accent,
        string title,
        string subtitle,
        int titleFontSize,
        int subtitleFontSize,
        int iconSize,
        int iconFontSize,
        int marginLeft = 8,
        int marginRight = 8,
        int marginTop = 4,
        int marginBottom = 4,
        int gap = 6,
        bool centerVertically = true,
        string? iconKey = null)
    {
        button.Text = string.Empty;
        button.TooltipText = string.Empty;

        var margin = new MarginContainer
        {
            Name = "CellMargin",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        button.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", marginLeft);
        margin.AddThemeConstantOverride("margin_right", marginRight);
        margin.AddThemeConstantOverride("margin_top", marginTop);
        margin.AddThemeConstantOverride("margin_bottom", marginBottom);

        var root = new HBoxContainer
        {
            Name = "CellRow",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Begin,
        };
        root.AddThemeConstantOverride("separation", gap);
        margin.AddChild(root);

        var iconPanel = new PanelContainer
        {
            Name = "IconPlaceholder",
            CustomMinimumSize = new Vector2(iconSize, iconSize),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = centerVertically ? Control.SizeFlags.ShrinkCenter : Control.SizeFlags.Fill,
        };
        root.AddChild(iconPanel);

        var iconLabel = new Label
        {
            Name = "IconGlyph",
            Text = ZhHans.Simplify(emblem),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        iconLabel.AddThemeFontSizeOverride("font_size", iconFontSize);
        iconPanel.AddChild(iconLabel);

        var iconTextureRect = new TextureRect
        {
            Name = "IconTexture",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        iconPanel.AddChild(iconTextureRect);

        var text = new VBoxContainer
        {
            Name = "CellText",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = centerVertically ? Control.SizeFlags.ShrinkCenter : Control.SizeFlags.Fill,
        };
        text.AddThemeConstantOverride("separation", 0);
        root.AddChild(text);

        var titleLabel = new Label
        {
            Name = "Title",
            Text = ZhHans.Simplify(title),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        titleLabel.AddThemeFontSizeOverride("font_size", titleFontSize);
        text.AddChild(titleLabel);

        var subtitleLabel = new Label
        {
            Name = "Subtitle",
            Text = ZhHans.Simplify(subtitle),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        subtitleLabel.AddThemeFontSizeOverride("font_size", subtitleFontSize);
        text.AddChild(subtitleLabel);

        var cell = new ButtonCell(button, accent, iconPanel, iconLabel, titleLabel, subtitleLabel)
        {
            _iconTextureRect = iconTextureRect,
        };
        cell.SetIconKey(iconKey);
        cell.ApplyColors();
        return cell;
    }

    public void SetIconKey(string? iconKey)
    {
        _iconKey = iconKey;
        ApplyIconTexture();
    }

    private void ApplyIconTexture()
    {
        if (_iconTextureRect is null)
        {
            return;
        }

        var sizePx = Math.Max(16, (int)Math.Round(_iconPanel.CustomMinimumSize.X));
        var tex = _iconKey is not null ? PixelArtLibrary.GetUiIconThumb(_iconKey, sizePx) : null;
        if (tex is not null)
        {
            _iconTextureRect.Texture = tex;
            _iconTextureRect.Visible = true;
            _iconLabel.Visible = false;
        }
        else
        {
            _iconTextureRect.Texture = null;
            _iconTextureRect.Visible = false;
            _iconLabel.Visible = true;
        }
    }

    public void SetText(string title, string? subtitle = null)
    {
        var simplifiedTitle = ZhHans.Simplify(title);
        if (_titleLabel.Text != simplifiedTitle)
        {
            _titleLabel.Text = simplifiedTitle;
        }

        if (subtitle is not null)
        {
            var simplifiedSubtitle = ZhHans.Simplify(subtitle);
            if (_subtitleLabel.Text != simplifiedSubtitle)
            {
                _subtitleLabel.Text = simplifiedSubtitle;
            }
        }
    }

    public void SetDimmed(bool dimmed)
    {
        if (_dimmed == dimmed)
        {
            return;
        }

        _dimmed = dimmed;
        ApplyColors();
    }

    public void SetAccent(Color accent)
    {
        _accent = accent;
        ApplyColors();
    }

    private void ApplyColors()
    {
        if (_iconTextureRect is not null)
        {
            _iconTextureRect.Modulate = _dimmed ? new Color(0.58f, 0.62f, 0.66f, 0.85f) : Colors.White;
        }

        _titleLabel.AddThemeColorOverride("font_color", _dimmed ? DimmedTitle : UiPalette.BrightText);
        _subtitleLabel.AddThemeColorOverride("font_color", _dimmed ? DimmedSubtitle : UiPalette.SoftText);
        // Dimmed cells keep their family hue on the icon glyph and badge
        // border so a grayed-out upgrade still reads as part of its chain.
        _iconLabel.AddThemeColorOverride(
            "font_color",
            _dimmed
                ? new Color(_accent.R, _accent.G, _accent.B, 0.74f)
                : _accent.Lightened(0.34f));

        var box = new StyleBoxFlat
        {
            BgColor = _dimmed ? DimmedIconBg : _accent.Darkened(0.68f),
            BorderColor = _dimmed
                ? new Color(_accent.R, _accent.G, _accent.B, 0.78f)
                : _accent.Darkened(0.12f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 0,
            ContentMarginRight = 0,
            ContentMarginTop = 0,
            ContentMarginBottom = 0,
        };
        _iconPanel.AddThemeStyleboxOverride("panel", box);
    }
}
