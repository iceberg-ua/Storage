using Microsoft.Maui.Layouts;

namespace Storage.App.Controls;

/// <summary>
/// Small things followed by one label that may be long: a pin and a location's path. The
/// last child gets only the width the others leave, so its text ends in "…" when it does
/// not fit. A <c>HorizontalStackLayout</c> measures every child with unlimited width, so a
/// label in it never shortens and is cut off at the edge instead. Takes no more width than
/// it needs, so a chip around it still fits its text.
/// </summary>
public class IconLabelRow : Layout
{
    public static readonly BindableProperty SpacingProperty = BindableProperty.Create(
        nameof(Spacing), typeof(double), typeof(IconLabelRow), 0.0,
        propertyChanged: (b, _, _) => ((IconLabelRow)b).InvalidateMeasure());

    /// <summary>The gap between two children.</summary>
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    private sealed class Manager(IconLabelRow layout) : ILayoutManager
    {
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var padding = layout.Padding;
            var available = widthConstraint - padding.HorizontalThickness;
            double used = 0, height = 0;

            // In order, each with what is left: the last one, the label, gets the rest.
            foreach (var child in Visible())
            {
                if (used > 0)
                    used += layout.Spacing;
                var size = child.Measure(Math.Max(0, available - used), double.PositiveInfinity);
                used += size.Width;
                height = Math.Max(height, size.Height);
            }

            return new Size(used + padding.HorizontalThickness, height + padding.VerticalThickness);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var padding = layout.Padding;
            var x = bounds.X + padding.Left;
            var height = bounds.Height - padding.VerticalThickness;

            foreach (var child in Visible())
            {
                var size = child.DesiredSize;
                child.Arrange(new Rect(x, bounds.Y + padding.Top + (height - size.Height) / 2, size.Width, size.Height));
                x += size.Width + layout.Spacing;
            }

            return bounds.Size;
        }

        private IEnumerable<IView> Visible() =>
            layout.Where(child => child.Visibility != Visibility.Collapsed);
    }
}
