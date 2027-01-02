using System;
using System.Collections.Generic;
using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Self-painted shell material (§4.3, batch 87.1.2).
/// StyleBoxFlat cannot draw a vertical gradient or a three-layer brass frame,
/// so every shell control paints through this StyleBox subclass: soft drop
/// shadow, optional outer glow, gradient fill, optional top highlight band and
/// up to three concentric anti-aliased strokes.
/// </summary>
public sealed partial class BrassStyleBox : StyleBox
{
    private Color _fillTop = UiPalette.Slate;
    private Color _fillBottom = UiPalette.Slate;
    private int _radius = 8;
    private Color _outerColor = UiPalette.Ink;
    private float _outerWidth;
    private Color _midColor = UiPalette.BrassLo;
    private float _midWidth;
    private Color _innerColor = UiPalette.Brass;
    private float _innerWidth;
    private Color _highlightColor = new(UiPalette.Bone, 0.07f);
    private float _highlightHeight;
    private Color _shadowColor = new(UiPalette.Ink, 0.6f);
    private float _shadowSize;
    private Vector2 _shadowOffset = Vector2.Zero;
    private Color _glowColor = new(UiPalette.Gold, 0f);
    private float _glowSize;

    public Color FillTop { get => _fillTop; set { _fillTop = value; EmitChanged(); } }

    public Color FillBottom { get => _fillBottom; set { _fillBottom = value; EmitChanged(); } }

    /// <summary>Flat fill: assigns both gradient ends.</summary>
    public Color Fill
    {
        get => _fillTop;
        set
        {
            _fillTop = value;
            _fillBottom = value;
            EmitChanged();
        }
    }

    public int Radius { get => _radius; set { _radius = Math.Max(0, value); EmitChanged(); } }

    public Color OuterColor { get => _outerColor; set { _outerColor = value; EmitChanged(); } }

    public float OuterWidth { get => _outerWidth; set { _outerWidth = Math.Max(0f, value); EmitChanged(); } }

    public Color MidColor { get => _midColor; set { _midColor = value; EmitChanged(); } }

    public float MidWidth { get => _midWidth; set { _midWidth = Math.Max(0f, value); EmitChanged(); } }

    public Color InnerColor { get => _innerColor; set { _innerColor = value; EmitChanged(); } }

    public float InnerWidth { get => _innerWidth; set { _innerWidth = Math.Max(0f, value); EmitChanged(); } }

    /// <summary>Single-stroke alias; probes and flat frames read this.</summary>
    public Color BorderColor { get => _midColor; set => MidColor = value; }

    /// <summary>Single-stroke alias; probes and flat frames read this.</summary>
    public float BorderWidth { get => _midWidth; set => MidWidth = value; }

    public Color HighlightColor { get => _highlightColor; set { _highlightColor = value; EmitChanged(); } }

    public float HighlightHeight { get => _highlightHeight; set { _highlightHeight = Math.Max(0f, value); EmitChanged(); } }

    public Color ShadowColor { get => _shadowColor; set { _shadowColor = value; EmitChanged(); } }

    public float ShadowSize { get => _shadowSize; set { _shadowSize = Math.Max(0f, value); EmitChanged(); } }

    public Vector2 ShadowOffset { get => _shadowOffset; set { _shadowOffset = value; EmitChanged(); } }

    public Color GlowColor { get => _glowColor; set { _glowColor = value; EmitChanged(); } }

    public float GlowSize { get => _glowSize; set { _glowSize = Math.Max(0f, value); EmitChanged(); } }

    /// <summary>
    /// Copies every field plus the base content margins. The engine resource
    /// duplicate loses the C# subclass, so clones are made here.
    /// </summary>
    public BrassStyleBox Clone()
    {
        var copy = new BrassStyleBox
        {
            _fillTop = _fillTop,
            _fillBottom = _fillBottom,
            _radius = _radius,
            _outerColor = _outerColor,
            _outerWidth = _outerWidth,
            _midColor = _midColor,
            _midWidth = _midWidth,
            _innerColor = _innerColor,
            _innerWidth = _innerWidth,
            _highlightColor = _highlightColor,
            _highlightHeight = _highlightHeight,
            _shadowColor = _shadowColor,
            _shadowSize = _shadowSize,
            _shadowOffset = _shadowOffset,
            _glowColor = _glowColor,
            _glowSize = _glowSize,
        };
        copy.SetContentMargin(Side.Left, GetContentMargin(Side.Left));
        copy.SetContentMargin(Side.Top, GetContentMargin(Side.Top));
        copy.SetContentMargin(Side.Right, GetContentMargin(Side.Right));
        copy.SetContentMargin(Side.Bottom, GetContentMargin(Side.Bottom));
        return copy;
    }

    public override Vector2 _GetMinimumSize() =>
        new(
            GetContentMargin(Side.Left) + GetContentMargin(Side.Right),
            GetContentMargin(Side.Top) + GetContentMargin(Side.Bottom));

    public override Rect2 _GetDrawRect(Rect2 rect)
    {
        var grow = Math.Max(_shadowSize + Math.Max(0f, _shadowOffset.Y), _glowSize);
        return rect.Grow(grow);
    }

    public override bool _TestMask(Vector2 point, Rect2 rect) => rect.HasPoint(point);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f)
        {
            return;
        }

        if (_shadowSize > 0f && _shadowColor.A > 0f)
        {
            DrawSoftLayers(toCanvasItem, rect, _shadowColor, _shadowSize, _shadowOffset);
        }

        if (_glowSize > 0f && _glowColor.A > 0f)
        {
            DrawSoftLayers(toCanvasItem, rect, _glowColor, _glowSize, Vector2.Zero);
        }

        AddRoundedFill(toCanvasItem, rect, _radius, _fillTop, _fillBottom);

        var inset = _outerWidth + _midWidth + _innerWidth;
        if (_highlightHeight > 0f && _highlightColor.A > 0f &&
            rect.Size.X > inset * 2f && rect.Size.Y > inset * 2f)
        {
            var band = new Rect2(
                rect.Position.X + inset,
                rect.Position.Y + inset,
                rect.Size.X - inset * 2f,
                Math.Min(_highlightHeight, rect.Size.Y - inset * 2f));
            AddRoundedFill(toCanvasItem, band, Math.Max(0f, _radius - inset), _highlightColor, _highlightColor);
        }

        var offset = AddStroke(toCanvasItem, rect, 0f, _outerWidth, _outerColor);
        offset = AddStroke(toCanvasItem, rect, offset, _midWidth, _midColor);
        AddStroke(toCanvasItem, rect, offset, _innerWidth, _innerColor);
    }

    private void DrawSoftLayers(Rid item, Rect2 rect, Color color, float size, Vector2 offset)
    {
        const int layers = 4;
        var layerColor = new Color(color, color.A / layers);
        for (var i = layers; i >= 1; i--)
        {
            var grow = size * i / layers;
            var layer = new Rect2(rect.Position + offset, rect.Size).Grow(grow);
            AddRoundedFill(item, layer, _radius + grow, layerColor, layerColor);
        }
    }

    private float AddStroke(Rid item, Rect2 rect, float offset, float width, Color color)
    {
        if (width <= 0f || color.A <= 0f)
        {
            return offset;
        }

        var inset = offset + width * 0.5f;
        var band = rect.Grow(-inset);
        if (band.Size.X <= 0f || band.Size.Y <= 0f)
        {
            return offset + width;
        }

        var points = RoundedPath(band, Math.Max(0f, _radius - inset));
        var ring = new Vector2[points.Length + 1];
        Array.Copy(points, ring, points.Length);
        ring[points.Length] = points[0];
        var colors = new Color[ring.Length];
        Array.Fill(colors, color);
        RenderingServer.CanvasItemAddPolyline(item, ring, colors, width, true);
        return offset + width;
    }

    private static void AddRoundedFill(Rid item, Rect2 rect, float radius, Color top, Color bottom)
    {
        var points = RoundedPath(rect, radius);
        var colors = new Color[points.Length];
        var height = Math.Max(1f, rect.Size.Y);
        for (var i = 0; i < points.Length; i++)
        {
            var t = Math.Clamp((points[i].Y - rect.Position.Y) / height, 0f, 1f);
            colors[i] = top.Lerp(bottom, t);
        }

        RenderingServer.CanvasItemAddPolygon(item, points, colors, Array.Empty<Vector2>(), new Rid());
    }

    private static Vector2[] RoundedPath(Rect2 rect, float radius)
    {
        var limit = Math.Min(rect.Size.X, rect.Size.Y) * 0.5f;
        var r = Math.Clamp(radius, 0f, Math.Max(0f, limit));
        var points = new List<Vector2>();
        if (r <= 0.01f)
        {
            points.Add(rect.Position);
            points.Add(new Vector2(rect.End.X, rect.Position.Y));
            points.Add(rect.End);
            points.Add(new Vector2(rect.Position.X, rect.End.Y));
            return points.ToArray();
        }

        const int segments = 6;
        AddCorner(points, new Vector2(rect.Position.X + r, rect.Position.Y + r), r, Mathf.Pi, Mathf.Pi * 1.5f, segments);
        AddCorner(points, new Vector2(rect.End.X - r, rect.Position.Y + r), r, Mathf.Pi * 1.5f, Mathf.Tau, segments);
        AddCorner(points, new Vector2(rect.End.X - r, rect.End.Y - r), r, 0f, Mathf.Pi * 0.5f, segments);
        AddCorner(points, new Vector2(rect.Position.X + r, rect.End.Y - r), r, Mathf.Pi * 0.5f, Mathf.Pi, segments);
        return Dedupe(points);
    }

    private static void AddCorner(List<Vector2> points, Vector2 center, float radius, float from, float to, int segments)
    {
        for (var i = 0; i <= segments; i++)
        {
            var angle = Mathf.Lerp(from, to, i / (float)segments);
            points.Add(center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
        }
    }

    private static Vector2[] Dedupe(List<Vector2> points)
    {
        var result = new List<Vector2>(points.Count);
        foreach (var point in points)
        {
            if (result.Count > 0 && result[result.Count - 1].DistanceTo(point) < 0.01f)
            {
                continue;
            }

            result.Add(point);
        }

        if (result.Count > 1 && result[0].DistanceTo(result[result.Count - 1]) < 0.01f)
        {
            result.RemoveAt(result.Count - 1);
        }

        return result.ToArray();
    }
}
