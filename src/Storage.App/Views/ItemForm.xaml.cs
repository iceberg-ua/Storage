using System.ComponentModel;

namespace Storage.App.Views;

public partial class ItemForm : ContentView
{
    private bool _stacked;

    public ItemForm()
    {
        InitializeComponent();
    }

    // Dispatched, not run in place. A new path raises PropertyChanged before the label's
    // platform view has the text, so measuring then would see the old path. And a size
    // change arrives during layout, where changing the grid's rows would ask for another
    // layout in the middle of this one.
    private void OnQuantityRowSizeChanged(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(ArrangeQuantityRow);

    private void OnLocationPathChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == Label.TextProperty.PropertyName)
            Dispatcher.Dispatch(ArrangeQuantityRow);
    }

    // Beside the stepper, the location field has what is left of the row. On a 360 dp
    // phone, or with large text, that is too little for "Garage › Shelf 2", which was cut
    // to "…helf 2". The location then moves under the quantity, at full width. Worked out
    // from sizes that are the same in either arrangement, so it does not flip back and
    // forth.
    private void ArrangeQuantityRow()
    {
        if (QuantityRow.Width <= 0 || LocationField.Width <= 0 || LocationPath.Width <= 0)
            return;

        // The field's padding, pin and chevron around the text.
        var chrome = LocationField.Width - LocationPath.Width;
        var room = QuantityRow.Width - QuantityBlock.Width - QuantityRow.ColumnSpacing - chrome;
        var needed = LocationPath.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
        var stacked = needed > room;
        if (stacked == _stacked)
            return;
        _stacked = stacked;

        // A second row only while it is used: an empty one would still add RowSpacing.
        QuantityRow.RowDefinitions = stacked
            ? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)]
            : [new RowDefinition(GridLength.Auto)];
        Grid.SetRow(LocationBlock, stacked ? 1 : 0);
        Grid.SetColumn(LocationBlock, stacked ? 0 : 1);
        Grid.SetColumnSpan(LocationBlock, stacked ? 2 : 1);
    }
}
