using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Storage.App.Services;
using Storage.Core.Data;
using Storage.Core.Repositories;
using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

// The Locations tab: every top-level location as a card, with its cover, its
// description on one line and what is inside it. Opening one pushes that location's own
// page. Search opens the Find page on its Places tab.
public partial class LocationsViewModel : ObservableObject
{
    private readonly ILocationRepository _locationRepository;
    private readonly LocationDeletion _deletion;

    [ObservableProperty]
    private bool _isLoading;

    /// <summary>"14 locations · 5 at the top level".</summary>
    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private ObservableCollection<PlaceTile> _places = [];

    /// <summary>
    /// Set after the first load, so the empty state does not flash up on every cold
    /// start before the cards arrive.
    /// </summary>
    [ObservableProperty]
    private bool _isLoaded;

    private readonly LoadTracker _loads;

    public LocationsViewModel(ILocationRepository locationRepository, LocationDeletion deletion, DataChanges changes)
    {
        _locationRepository = locationRepository;
        _deletion = deletion;
        _loads = new LoadTracker(changes);
    }

    /// <summary>On every appearance; reads only if something was saved since the last load.</summary>
    public Task AppearAsync() => _loads.IsStale ? LoadLocationsCommand.ExecuteAsync(null) : Task.CompletedTask;

    [RelayCommand]
    private async Task LoadLocationsAsync()
    {
        var version = _loads.Start();
        IsLoading = true;
        try
        {
            var cards = await _locationRepository.GetTopLevelCardsAsync();
            Places = new ObservableCollection<PlaceTile>(cards.Select(c => new PlaceTile(c)));
            Summary = FormatSummary(await _locationRepository.CountAsync(), cards.Count);

            IsLoaded = true;
            _loads.Loaded(version);
        }
        catch (Exception ex)
        {
            // Called from OnAppearing, an async void handler, where an exception would
            // end the app.
            await Shell.Current.DisplayAlertAsync(
                AppResources.Locations_CouldNotLoad, $"{AppResources.Error_TryAgainInAMoment}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
        finally
        {
            IsLoading = false;
        }
    }

    // No-break spaces keep each count with its words, so on a narrow screen the line
    // breaks at the dot rather than leaving "level" on a line of its own.
    private static string FormatSummary(int total, int topLevel)
    {
        var all = Loc.Count(AppResources.Count_Locations, total);
        return total == topLevel ? all : Loc.Format(AppResources.Locations_AtTopLevel, all, topLevel);
    }

    [RelayCommand]
    private Task SearchAsync() => Shell.Current.GoToAsync(Routes.Search(places: true));

    [RelayCommand]
    private Task OpenPlaceAsync(PlaceTile place) => Shell.Current.GoToAsync(Routes.Place(place.LocationId));

    // The card's swipe. Reloads afterwards, so the summary's counts follow.
    [RelayCommand]
    private async Task DeletePlaceAsync(PlaceTile place)
    {
        if (await _deletion.ConfirmAndDeleteAsync(place.LocationId, place.Name))
            await LoadLocationsAsync();
    }

    [RelayCommand]
    private Task NavigateToCreateAsync() =>
        Shell.Current.GoToAsync(Routes.Create(CreateKind.Location));

    // A new item at the top level; inside a location, its own page adds one there.
    [RelayCommand]
    private Task NewItemAsync() => Shell.Current.GoToAsync(Routes.Snap());

}
