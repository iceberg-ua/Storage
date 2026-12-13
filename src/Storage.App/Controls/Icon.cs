namespace Storage.App.Controls;

/// <summary>
/// One of <see cref="Icons"/>, drawn as a vector at <see cref="Size"/> in
/// <see cref="Color"/>: the mockups' line icons, in place of emoji, which look different on
/// every phone and cannot take the theme's colours.
/// </summary>
/// <remarks>
/// The glyphs sit on a 24-unit grid, so the canvas is scaled by Size / 24 rather than the
/// glyph stretched to fit: stretching would blow a small glyph such as a chevron up to the
/// full box. <see cref="Weight"/> is on the same grid, so it scales with it.
/// Drawn on a canvas rather than with a Shapes.Path: MAUI 11's Path moves some glyphs by
/// an outline it works out itself, which pushed the pin and the main-photo heart up and
/// left and cut the pin's top off. Here nothing moves the glyph but the grid.
/// Decorative: hidden from screen readers, so the control it sits in carries the words.
/// </remarks>
public class Icon : GraphicsView, IDrawable
{
    public static readonly BindableProperty GlyphProperty = BindableProperty.Create(
        nameof(Glyph), typeof(string), typeof(Icon), null, propertyChanged: (b, _, _) => ((Icon)b).UpdateGlyph());

    public static readonly BindableProperty SizeProperty = BindableProperty.Create(
        nameof(Size), typeof(double), typeof(Icon), 20.0, propertyChanged: (b, _, _) => ((Icon)b).UpdateSize());

    /// <summary>The stroke width on the 24-unit grid, as the SVG's stroke-width.</summary>
    public static readonly BindableProperty WeightProperty = BindableProperty.Create(
        nameof(Weight), typeof(double), typeof(Icon), 2.0, propertyChanged: (b, _, _) => ((Icon)b).Invalidate());

    public static readonly BindableProperty ColorProperty = BindableProperty.Create(
        nameof(Color), typeof(Color), typeof(Icon), Colors.Black, propertyChanged: (b, _, _) => ((Icon)b).Invalidate());

    /// <summary>Filled instead of outlined: the ⋯ dots, the main photo's heart.</summary>
    public static readonly BindableProperty IsFilledProperty = BindableProperty.Create(
        nameof(IsFilled), typeof(bool), typeof(Icon), false, propertyChanged: (b, _, _) => ((Icon)b).Invalidate());

    private const float GridUnits = 24;

    private PathF? _glyph;

    public Icon()
    {
        Drawable = this;
        BackgroundColor = Colors.Transparent;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        UpdateSize();
    }

    public string? Glyph
    {
        get => (string?)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public double Weight
    {
        get => (double)GetValue(WeightProperty);
        set => SetValue(WeightProperty, value);
    }

    public Color Color
    {
        get => (Color)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public bool IsFilled
    {
        get => (bool)GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (_glyph is null)
            return;

        var size = (float)Size;
        var scale = size / GridUnits;

        canvas.SaveState();

        // The grid's box in the middle of the view, should a parent stretch the view.
        canvas.Translate(((float)Width - size) / 2, ((float)Height - size) / 2);
        canvas.Scale(scale, scale);

        if (IsFilled)
        {
            canvas.FillColor = Color;
            canvas.FillPath(_glyph);
        }
        else
        {
            canvas.StrokeColor = Color;
            canvas.StrokeSize = (float)Weight;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(_glyph);
        }

        canvas.RestoreState();
    }

    private void UpdateGlyph()
    {
        _glyph = string.IsNullOrEmpty(Glyph) ? null : PathBuilder.Build(Glyph);
        Invalidate();
    }

    private void UpdateSize()
    {
        WidthRequest = Size;
        HeightRequest = Size;
        Invalidate();
    }
}
