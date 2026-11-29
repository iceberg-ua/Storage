using Microsoft.Maui.Layouts;

namespace Storage.App.Controls;

/// <summary>
/// Lays its children out left to right, starting a new row when the next one would not
/// fit: tag chips, filters, a path of links. Used instead of <c>FlexLayout</c>, which on
/// Android counts a child's margin twice and places children in single precision, so a
/// chip could come out a pixel narrower than its text and lose its last letter. Left to
/// right only: it does not mirror for right-to-left languages.
/// </summary>
public class WrapLayout : Layout
{
    public static readonly BindableProperty SpacingProperty = BindableProperty.Create(
        nameof(Spacing), typeof(double), typeof(WrapLayout), 0.0, propertyChanged: Invalidate);

    public static readonly BindableProperty RunSpacingProperty = BindableProperty.Create(
        nameof(RunSpacing), typeof(double), typeof(WrapLayout), 0.0, propertyChanged: Invalidate);

    /// <summary>The gap between two children in a row.</summary>
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    /// <summary>The gap between two rows.</summary>
    public double RunSpacing { get => (double)GetValue(RunSpacingProperty); set => SetValue(RunSpacingProperty, value); }

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    private static void Invalidate(BindableObject bindable, object oldValue, object newValue) =>
        ((WrapLayout)bindable).InvalidateMeasure();

    private sealed class Manager(WrapLayout layout) : ILayoutManager
    {
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var padding = layout.Padding;
            var width = widthConstraint - padding.HorizontalThickness;

            foreach (var child in Visible())
                child.Measure(width, double.PositiveInfinity);

            var (used, height) = Place(width, arrange: null);
            var measuredWidth = double.IsInfinity(widthConstraint) ? used : width;
            return new Size(measuredWidth + padding.HorizontalThickness, height + padding.VerticalThickness);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var padding = layout.Padding;
            var origin = new Point(bounds.X + padding.Left, bounds.Y + padding.Top);
            Place(bounds.Width - padding.HorizontalThickness, (child, rect) =>
                child.Arrange(rect.Offset(origin.X, origin.Y)));
            return bounds.Size;
        }

        // Walks the children in rows of the given width, from their measured sizes. Each
        // is arranged at its own size, at the top of its row; returns the widest row and
        // the total height.
        private (double Width, double Height) Place(double width, Action<IView, Rect>? arrange)
        {
            double x = 0, y = 0, rowHeight = 0, widest = 0;
            var first = true;

            foreach (var child in Visible())
            {
                var size = child.DesiredSize;
                // A hair of tolerance: the arrange width is rounded to whole pixels, and a
                // row that fitted when measured must still fit when arranged.
                if (!first && x + layout.Spacing + size.Width > width + 0.01)
                {
                    y += rowHeight + layout.RunSpacing;
                    x = 0;
                    rowHeight = 0;
                    first = true;
                }

                if (!first)
                    x += layout.Spacing;
                arrange?.Invoke(child, new Rect(x, y, size.Width, size.Height));
                x += size.Width;
                rowHeight = Math.Max(rowHeight, size.Height);
                widest = Math.Max(widest, x);
                first = false;
            }

            return (widest, y + rowHeight);
        }

        private IEnumerable<IView> Visible() =>
            layout.Where(child => child.Visibility != Visibility.Collapsed);
    }
}
