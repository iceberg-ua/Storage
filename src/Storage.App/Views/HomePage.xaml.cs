using Storage.App.ViewModels;
using Storage.App.Services;

namespace Storage.App.Views;

public partial class HomePage : ContentPage
{
    private readonly HomeViewModel _viewModel;

    public HomePage(HomeViewModel viewModel)
    {
        InitializeComponent();
        // Padded by the system bars without MAUI, which padded it a frame late (VOL-84).
        SystemBars.PadPage(this);
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    // Every appearance; LoadAsync catches its own failures, since an exception escaping
    // this async void handler would end the app.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.AppearAsync();
    }
}
