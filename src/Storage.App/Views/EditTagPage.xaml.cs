using System.ComponentModel;
using Storage.App.ViewModels;

namespace Storage.App.Views;

public partial class EditTagPage : ContentPage
{
    private readonly EditTagViewModel _viewModel;
    private bool _usageStacked;

    public EditTagPage(EditTagViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    // Dispatched, as in ItemForm: the label's platform view gets new text after
    // PropertyChanged, and a size change arrives in the middle of a layout pass.
    private void OnUsageRowSizeChanged(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(ArrangeUsageRow);

    private void OnUsageLabelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == Label.TextProperty.PropertyName)
            Dispatcher.Dispatch(ArrangeUsageRow);
    }

    // "Used by 7 items" sits beside Show items. With large text, or in a language where
    // both run longer, the count was squeezed into a column a word wide ("Є на / 7
    // пред / метах"). Then the button goes under it, at its own width.
    private void ArrangeUsageRow()
    {
        if (UsageRow.Width <= 0)
            return;

        var button = NaturalWidth(ShowItemsButton);
        var needed = NaturalWidth(UsageLabel);
        // A pixel of slack: a label exactly as wide as its column can still wrap its last
        // word once the widths are rounded.
        var stacked = ShowItemsButton.IsVisible && needed > UsageRow.Width - button - 12 - 1;
        if (stacked == _usageStacked)
            return;
        _usageStacked = stacked;

        // No empty column or row left behind to add its spacing.
        UsageRow.ColumnSpacing = stacked ? 0 : 12;
        UsageRow.RowDefinitions = stacked
            ? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)]
            : [new RowDefinition(GridLength.Auto)];
        Grid.SetRow(ShowItemsButton, stacked ? 1 : 0);
        Grid.SetColumn(ShowItemsButton, stacked ? 0 : 1);
        ShowItemsButton.HorizontalOptions = stacked ? LayoutOptions.Start : LayoutOptions.Fill;
    }

    // Measured at no width limit, then the cached measure dropped: Android's text view
    // keeps the one-line layout this builds, and the label could then draw on one clipped
    // line at very large text even after the row stacks.
    private static double NaturalWidth(View view)
    {
        var width = view.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
        ((IView)view).InvalidateMeasure();
        return width;
    }
}
