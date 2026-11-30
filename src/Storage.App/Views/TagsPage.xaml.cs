using Storage.App.ViewModels;
using Storage.App.Services;

namespace Storage.App.Views;

public partial class TagsPage : ContentPage
{
    private readonly TagsViewModel _viewModel;

    public TagsPage(TagsViewModel viewModel)
    {
        InitializeComponent();
        // Padded by the system bars without MAUI, which padded it a frame late (VOL-84).
        SystemBars.PadPage(this);
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    // Reloads on every appearance so a rename, recolour, or new tag made on the edit
    // page is reflected when we come back to this one.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.AppearAsync();
    }
}
