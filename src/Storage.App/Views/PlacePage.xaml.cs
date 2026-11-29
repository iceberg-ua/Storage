using Storage.App.ViewModels;
using Storage.App.Resources.Strings;

namespace Storage.App.Views;

public partial class PlacePage : ContentPage
{
    private readonly PlaceViewModel _viewModel;

    public PlacePage(PlaceViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;

        // The header sits inside the list, so it is pointed at the page's view model
        // directly rather than found by a RelativeSource lookup from inside the header,
        // which is unreliable on Android.
        Header.BindingContext = _viewModel;
    }

    private static string SubLocationText => AppResources.Place_SubLocation;

    // Sub-location's width with its label, measured while it has one.
    private double _subLocationWidth;

    // Both buttons at full width need about 394 dp at the default text size, more than
    // many phones have. The Auto column takes its share first, so New item here would
    // be squeezed and cut off. Sub-location drops to a round icon instead; its
    // description still reads "New location inside …".
    private void OnAddRowSizeChanged(object? sender, EventArgs e)
    {
        if (AddRow.Width <= 0)
            return;

        if (SubLocationButton.Text is not null)
            _subLocationWidth = SubLocationButton.Measure(double.PositiveInfinity, double.PositiveInfinity).Width;
        var needed = NewItemButton.Measure(double.PositiveInfinity, double.PositiveInfinity).Width
                     + AddRow.ColumnSpacing + _subLocationWidth;

        var fits = needed <= AddRow.Width;
        SubLocationButton.Text = fits ? SubLocationText : null;
        // 17 + the 22 icon + 17 makes a 56 disc, as tall as the button.
        SubLocationButton.Padding = fits ? new Thickness(14, 0, 18, 0) : new Thickness(17, 0);
    }

    /// <summary>Which location this page shows, for jumping back to it from a deeper one.</summary>
    public int LocationId => _viewModel.LocationId;

    // Every appearance, not just the first: the edit form and the create page both pop
    // back here, and what they changed should show at once. LoadAsync catches its own
    // failures, since an exception escaping this async void handler would end the app.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }
}
