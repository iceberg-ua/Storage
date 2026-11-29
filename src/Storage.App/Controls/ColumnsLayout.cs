using Microsoft.Maui.Layouts;

namespace Storage.App.Controls;

/// <summary>
/// A grid of equal columns that fills row by row, for a bound list: the location cards on
/// Home, the colour swatches on a tag's page. Each child gets the column's width, and
/// every child in a row the height of the tallest, so cards line up. Used instead of a
/// <c>FlexLayout</c> with a percentage basis, which on Android measures a child as if it
/// had unlimited width: text that wraps in the card was given one line of height and
/// cut off. Left to right only: it does not mirror for right-to-left languages.
/// </summary>
public class ColumnsLayout : Layout
{
    public static readonly BindableProperty ColumnsProperty = BindableProperty.Create(
        nameof(Columns), typeof(int), typeof(ColumnsLayout), 2, propertyChanged: Invalidate,
        validateValue: (_, value) => (int)value > 0);

    public static readonly BindableProperty ColumnSpacingProperty = BindableProperty.Create(
        nameof(ColumnSpacing), typeof(double), typeof(ColumnsLayout), 0.0, propertyChanged: Invalidate);

    public static readonly BindableProperty RowSpacingProperty = BindableProperty.Create(
        nameof(RowSpacing), typeof(double), typeof(ColumnsLayout), 0.0, propertyChanged: Invalidate);

    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public double ColumnSpacing { get => (double)GetValue(ColumnSpacingProperty); set => SetValue(ColumnSpacingProperty, value); }
    public double RowSpacing { get => (double)GetValue(RowSpacingProperty); set => SetValue(RowSpacingProperty, value); }

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    private static void Invalidate(BindableObject bindable, object oldValue, object newValue) =>
        ((ColumnsLayout)bindable).InvalidateMeasure();

    private sealed class Manager(ColumnsLayout layout) : ILayoutManager
    {
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var padding = layout.Padding;
            var width = widthConstraint - padding.HorizontalThickness;
            var height = Rows(width, arrange: null);
            // Meant for a vertical page; given no width limit, it claims none.
            return new Size(double.IsInfinity(widthConstraint) ? 0 : widthConstraint, height + padding.VerticalThickness);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var padding = layout.Padding;
            var left = bounds.X + padding.Left;
            var top = bounds.Y + padding.Top;
            Rows(bounds.Width - padding.HorizontalThickness, (child, rect) =>
                child.Arrange(rect.Offset(left, top)));
            return bounds.Size;
        }

        // Measures each row's children at the column width, then arranges them at that
        // width and the row's height. Returns the total height.
        private double Rows(double width, Action<IView, Rect>? arrange)
        {
            var columns = layout.Columns;
            var columnWidth = Math.Max(0, (width - layout.ColumnSpacing * (columns - 1)) / columns);
            var children = layout.Where(child => child.Visibility != Visibility.Collapsed).ToList();

            double y = 0;
            for (var start = 0; start < children.Count; start += columns)
            {
                var row = children.Skip(start).Take(columns).ToList();
                var rowHeight = row.Max(child => child.Measure(columnWidth, double.PositiveInfinity).Height);

                for (var i = 0; i < row.Count; i++)
                    arrange?.Invoke(row[i], new Rect(i * (columnWidth + layout.ColumnSpacing), y, columnWidth, rowHeight));

                y += rowHeight + layout.RowSpacing;
            }

            return children.Count == 0 ? 0 : y - layout.RowSpacing;
        }
    }
}
