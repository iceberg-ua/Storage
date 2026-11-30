using Storage.App.ViewModels;
using Storage.App.Services;

namespace Storage.App.Views;

/// <summary>
/// The Find tab, and the same page pushed as "search" from a location's page or the
/// Locations tab, with the place or the Places tab already chosen.
/// </summary>
public partial class FindPage : ContentPage
{
    private readonly FindViewModel _viewModel;

    public FindPage(FindViewModel viewModel)
    {
        InitializeComponent();
        // Padded by the system bars without MAUI, which padded it a frame late (VOL-84).
        SystemBars.PadPage(this);
        _viewModel = viewModel;
        BindingContext = _viewModel;

        // The idle header sits inside a list; pointed at the view model directly, as on
        // a location's page, rather than found by a lookup from inside the header.
        IdleHeader.BindingContext = _viewModel;

        // At rest the list leads with recent searches and tags; while searching it has no
        // header at all. Swapped rather than hidden: a hidden header kept its height.
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FindViewModel.IsIdle))
                UpdateHeader();
        };
        UpdateHeader();
    }

    private void UpdateHeader()
    {
        var header = _viewModel.IsIdle ? IdleHeader : null;
        if (!ReferenceEquals(ItemList.Header, header))
            ItemList.Header = header;
    }

    // Every appearance, so an item edited or added elsewhere shows as it is now. The load
    // catches its own failures, since an exception escaping this async void handler would
    // end the app.
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Asked for by Home's search box. Here, once the page is on screen, since a box
        // that is not attached yet ignores Focus.
        if (_viewModel.TakeFocusRequest())
            Input.Focus();

        await _viewModel.AppearAsync();
    }
}
