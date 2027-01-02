using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Non-modal floating onboarding chip (iteration 83 batch 83.1). The panel itself
/// ignores mouse input so it never steals map/drag clicks; only its two small action
/// buttons accept clicks. Positioning avoids the hover card and screen bounds.
/// </summary>
public partial class OnboardingHud : PanelContainer
{
    [Signal]
    public delegate void DismissStepRequestedEventHandler();

    [Signal]
    public delegate void SkipAllRequestedEventHandler();

    /// <summary>Header of the shop onboarding step (§08 I5).</summary>
    public const string ShopStepHeader = "新手提示 · 第 6 步";

    /// <summary>Body of the shop onboarding step (§08 I5).</summary>
    public const string ShopStepBody =
        "打开道具商店：底栏最右侧的「店」按钮，用金币买下加钱、加木、治疗等道具；战斗进行中也能打开，买到的道具立刻生效。";

    private Label _stepLabel = null!;
    private Label _bodyLabel = null!;
    private Button _okButton = null!;
    private Button _skipButton = null!;
    private bool _guideTipVisible;
    private bool _shopTipVisible;
    private bool _shopStepDone;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 90;
        AddThemeStyleboxOverride("panel", UiKit.MakeFlatBox(new Color(UiPalette.SlateDeep, 0.96f), UiPalette.Accent, 2f, 8, 14f, 10f));

        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 8);
        AddChild(box);

        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        header.AddThemeConstantOverride("separation", 10);
        box.AddChild(header);

        _stepLabel = UiKit.CreateLabel("GuideStepLabel", "新手提示", 14, UiPalette.Accent);
        _stepLabel.VerticalAlignment = VerticalAlignment.Center;
        _stepLabel.MouseFilter = MouseFilterEnum.Ignore;
        header.AddChild(_stepLabel);

        var spacer = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        header.AddChild(spacer);

        _okButton = UiKit.CreateButton("GuideOkButton", "知道了", 13, accent: true);
        _okButton.CustomMinimumSize = new Vector2(74, 28);
        _okButton.FocusMode = Control.FocusModeEnum.None;
        _okButton.MouseFilter = MouseFilterEnum.Stop;
        _okButton.Pressed += () =>
        {
            if (_shopTipVisible)
            {
                CompleteShopStep();
            }

            EmitSignal(SignalName.DismissStepRequested);
        };
        header.AddChild(_okButton);

        _skipButton = UiKit.CreateButton("GuideSkipButton", "跳过引导", 13, accent: false);
        _skipButton.CustomMinimumSize = new Vector2(86, 28);
        _skipButton.FocusMode = Control.FocusModeEnum.None;
        _skipButton.MouseFilter = MouseFilterEnum.Stop;
        _skipButton.Pressed += () =>
        {
            CancelShopStep();
            EmitSignal(SignalName.SkipAllRequested);
        };
        header.AddChild(_skipButton);

        _bodyLabel = UiKit.CreateLabel("GuideBodyLabel", string.Empty, 15, UiPalette.BrightText, wrap: true);
        _bodyLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _bodyLabel.CustomMinimumSize = new Vector2(380, 0);
        _bodyLabel.MouseFilter = MouseFilterEnum.Ignore;
        box.AddChild(_bodyLabel);

        Visible = false;
    }

    public void PresentTip(
        string header,
        string body,
        Rect2 anchor,
        Rect2? avoidRect,
        float minTopY,
        float maxBottomY)
    {
        _guideTipVisible = true;
        _shopTipVisible = false;
        ShowTip(header, body, anchor, avoidRect, minTopY, maxBottomY);
    }

    /// <summary>
    /// Presents the shop step (§08 I5). Returns false when it cannot be
    /// shown: another tip is already on screen (the guide shows one tip at a
    /// time) or the step is already done.
    /// </summary>
    public bool PresentShopTip(Rect2 anchor, Rect2? avoidRect, float minTopY, float maxBottomY)
    {
        if (_shopStepDone || _guideTipVisible)
        {
            return false;
        }

        ShowTip(ShopStepHeader, ShopStepBody, anchor, avoidRect, minTopY, maxBottomY);
        _shopTipVisible = true;
        return true;
    }

    /// <summary>The shop was opened (or the step was acknowledged): the step is done.</summary>
    public void CompleteShopStep()
    {
        _shopStepDone = true;
        _shopTipVisible = false;
        Visible = false;
    }

    /// <summary>The step was skipped: it never comes back.</summary>
    public void CancelShopStep()
    {
        _shopStepDone = true;
        _shopTipVisible = false;
        Visible = false;
    }

    /// <summary>Re-arms the shop step (guide replay).</summary>
    public void ResetShopStep()
    {
        _shopStepDone = false;
        _shopTipVisible = false;
    }

    /// <summary>True while the shop step is on screen.</summary>
    public bool IsShopTipVisible => _shopTipVisible;

    /// <summary>True once the shop step is done (shop opened, acknowledged or skipped).</summary>
    public bool IsShopStepDone => _shopStepDone;

    /// <summary>Hides the guide tip; the shop tip keeps its own lifetime.</summary>
    public void HideTip()
    {
        _guideTipVisible = false;
        if (!_shopTipVisible)
        {
            Visible = false;
        }
    }

    private void ShowTip(
        string header,
        string body,
        Rect2 anchor,
        Rect2? avoidRect,
        float minTopY,
        float maxBottomY)
    {
        if (_stepLabel.Text != header)
        {
            _stepLabel.Text = header;
        }

        if (_bodyLabel.Text != body)
        {
            _bodyLabel.Text = body;
        }

        var size = GetCombinedMinimumSize();
        size.X = Math.Clamp(size.X, 380f, 480f);
        size.Y = Math.Max(size.Y, 76f);

        var anchorCenter = anchor.GetCenter();
        var preferred = new Vector2(anchorCenter.X - size.X * 0.5f, anchor.Position.Y - size.Y - 10f);
        SpanCandidates(anchor, size, out var c0, out var c1, out var c2, out var c3);

        var best = c0;
        var bestScore = CandidateScore(c0, size, anchor, avoidRect, minTopY, maxBottomY, preferred);
        foreach (var candidate in new[] { c1, c2, c3 })
        {
            var score = CandidateScore(candidate, size, anchor, avoidRect, minTopY, maxBottomY, preferred);
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        Position = ClampPos(best, size, minTopY, maxBottomY);
        Size = size;
        Visible = true;
    }

    private static void SpanCandidates(
        Rect2 anchor, Vector2 size,
        out Vector2 above, out Vector2 below, out Vector2 left, out Vector2 right)
    {
        var cx = anchor.GetCenter().X;
        var cy = anchor.GetCenter().Y;
        above = new Vector2(cx - size.X * 0.5f, anchor.Position.Y - size.Y - 10f);
        below = new Vector2(cx - size.X * 0.5f, anchor.End.Y + 10f);
        left = new Vector2(anchor.Position.X - size.X - 10f, cy - size.Y * 0.5f);
        right = new Vector2(anchor.End.X + 10f, cy - size.Y * 0.5f);
    }

    private static float CandidateScore(
        Vector2 rawPos, Vector2 size, Rect2 anchor, Rect2? avoidRect,
        float minTopY, float maxBottomY, Vector2 preferred)
    {
        var clamped = ClampPos(rawPos, size, minTopY, maxBottomY);
        var rect = new Rect2(clamped, size);
        var score = clamped.DistanceTo(preferred) * 0.05f + OverlapArea(rect, anchor) * 0.05f;
        if (avoidRect is Rect2 avoid)
        {
            score += OverlapArea(rect, avoid) * 2.0f;
        }

        return score;
    }

    private static Vector2 ClampPos(Vector2 rawPos, Vector2 size, float minTopY, float maxBottomY)
    {
        var maxX = Math.Max(8f, UiLayout.Width - size.X - 8f);
        var maxY = Math.Max(minTopY, maxBottomY - size.Y);
        return new Vector2(Math.Clamp(rawPos.X, 8f, maxX), Math.Clamp(rawPos.Y, minTopY, maxY));
    }

    private static float OverlapArea(Rect2 a, Rect2 b)
    {
        var inter = a.Intersects(b) ? a.Intersection(b) : new Rect2();
        return Math.Max(0f, inter.Size.X) * Math.Max(0f, inter.Size.Y);
    }
}
