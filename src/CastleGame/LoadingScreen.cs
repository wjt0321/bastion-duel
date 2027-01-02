using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Cold-start loading cover (§08 I4): dark backdrop, progress bar and
/// a stage caption (资产 / 音频 / 着色器) so the black screen is explained.
/// </summary>
public partial class LoadingScreen : Control
{
    private ProgressBar _bar = null!;
    private Label _stageLabel = null!;
    private Label _percentLabel = null!;

    /// <summary>Progress in the 0..1 range.</summary>
    public float Progress { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Name = "LoadingBackdrop",
            Color = UiPalette.Ink,
            MouseFilter = MouseFilterEnum.Stop,
        };
        UiKit.AddFullRect(this, backdrop);

        var center = new CenterContainer { Name = "LoadingCenter" };
        UiKit.AddFullRect(this, center);

        var card = new PanelContainer
        {
            Name = "LoadingCard",
            CustomMinimumSize = new Vector2(620, 0),
            MouseFilter = MouseFilterEnum.Stop,
        };
        card.AddThemeStyleboxOverride("panel", UiKit.MakeSlatePanel(40f, 30f));
        center.AddChild(card);

        var content = new VBoxContainer { Name = "LoadingContent" };
        content.AddThemeConstantOverride("separation", 14);
        card.AddChild(content);

        content.AddChild(UiKit.CreateLabel("LoadingTitle", "载入中", 38, UiPalette.BrightText, center: true, title: true));

        _stageLabel = UiKit.CreateLabel("LoadingStage", "正在准备资产…", 15, UiPalette.SoftText, center: true);
        content.AddChild(_stageLabel);

        _bar = new ProgressBar
        {
            Name = "LoadingBar",
            MinValue = 0,
            MaxValue = 1,
            Step = 0.0001,
            Value = 0,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 18),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bar.AddThemeStyleboxOverride("background", UiKit.MakeFlatBox(UiPalette.SlateDeep, UiPalette.BrassLo, 1f, 6));
        _bar.AddThemeStyleboxOverride("fill", UiKit.MakeFlatBox(UiPalette.Brass, UiPalette.BrassHi, 1f, 6));
        content.AddChild(_bar);

        _percentLabel = UiKit.CreateLabel("LoadingPercent", "0%", 14, UiPalette.DimText, center: true);
        content.AddChild(_percentLabel);
    }

    /// <summary>Sets the stage caption and the progress fill (0..1).</summary>
    public void SetStage(string stage, float progress)
    {
        Progress = Math.Clamp(progress, 0f, 1f);
        if (_stageLabel is not null)
        {
            _stageLabel.Text = stage;
        }

        if (_bar is not null)
        {
            _bar.Value = Progress;
        }

        if (_percentLabel is not null)
        {
            _percentLabel.Text = $"{(int)Math.Round(Progress * 100f)}%";
        }
    }

    /// <summary>Fills the bar and hides the cover.</summary>
    public void Done()
    {
        SetStage("准备就绪", 1f);
        Visible = false;
    }

    /// <summary>Creates the loading cover under the given parent and shows it.</summary>
    public static LoadingScreen Create(Node parent)
    {
        var screen = new LoadingScreen { Name = "LoadingScreen" };
        parent.AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        screen.Visible = true;
        return screen;
    }
}
