using Storage.App.ViewModels;

namespace Storage.App.Views;

public partial class ItemDetailPage : ContentPage
{
    private readonly ItemDetailViewModel _viewModel;

    public ItemDetailPage(ItemDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    // Fires again when the edit form pops back onto this page, which is exactly when
    // the values on show are stale — so this reloads every time, not just the first.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    private bool _actionsStacked;

    // Dispatched: a size change arrives in the middle of a layout pass.
    private void OnActionRowSizeChanged(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(ArrangeActionRow);

    // Move and Edit share the row half and half. "Перемістити" or "Verschieben" at the
    // largest text sizes needs more than half a narrow phone, and a Button cuts its text
    // off rather than wrapping a single word. Then each gets the full width, Edit on top.
    private void ArrangeActionRow()
    {
        var width = ActionRow.Width - ActionRow.Padding.HorizontalThickness;
        if (width <= 0)
            return;

        var half = (width - 10) / 2;
        var needed = Math.Max(NaturalWidth(MoveButton), NaturalWidth(EditButton));
        var stacked = needed > half;
        if (stacked == _actionsStacked)
            return;
        _actionsStacked = stacked;

        ActionRow.ColumnSpacing = stacked ? 0 : 10;
        ActionRow.ColumnDefinitions = stacked
            ? [new ColumnDefinition(GridLength.Star)]
            : [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)];
        ActionRow.RowDefinitions = stacked
            ? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)]
            : [new RowDefinition(GridLength.Auto)];
        Grid.SetColumn(EditButton, stacked ? 0 : 1);
        Grid.SetRow(EditButton, 0);
        Grid.SetRow(MoveButton, stacked ? 1 : 0);
    }

    // Measured at no width limit, then the cached measure dropped, so the button's next
    // real layout is not handed this one.
    private static double NaturalWidth(Button button)
    {
        var width = button.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
        ((IView)button).InvalidateMeasure();
        return width;
    }
}
