using Storage.App.ViewModels;
using Storage.App.Services;

namespace Storage.App.Views;

public partial class LocationsPage : ContentPage
{
    private readonly LocationsViewModel _viewModel;

    public LocationsPage(LocationsViewModel viewModel)
    {
        InitializeComponent();
        // Padded by the system bars without MAUI, which padded it a frame late (VOL-84).
        SystemBars.PadPage(this);
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.AppearAsync();
    }
}
