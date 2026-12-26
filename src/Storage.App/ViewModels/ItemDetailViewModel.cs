using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Storage.App.Services;
using Storage.Core.Models;
using Storage.Core.Repositories;
using Storage.Core.Services;
using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

// One item, pushed with an "itemId". Tapping a row in a list lands here rather than in
// the edit form: looking something up is by far the common action. The one change made
// often, the quantity, is made right here; everything else is behind Edit, and Delete
// sits in the ⋯ menu, a deliberate step away from a stray tap.
public partial class ItemDetailViewModel : ObservableObject, IQueryAttributable
{
    private readonly IItemRepository _itemRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly IPhotoService _photoService;
    private readonly PlacePicker _placePicker;

    // The page's writes and its reload, one at a time: quantity taps that queue up are
    // written in order, and a reload never shows a value a pending write is about to
    // replace. Ways off the page wait for it too (see LeaveAsync).
    private readonly SemaphoreSlim _gate = new(1, 1);

    private bool _isLeaving;

    private int _itemId;

    // Set once the item is gone, so the reload that fires while the page is popping
    // doesn't announce it missing on the way out.
    private bool _isDeleted;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDescription))]
    private string? _description;

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDecrease))]
    [NotifyPropertyChangedFor(nameof(CanIncrease))]
    [NotifyCanExecuteChangedFor(nameof(DecreaseQuantityCommand))]
    [NotifyCanExecuteChangedFor(nameof(IncreaseQuantityCommand))]
    private int _quantity = 1;

    public bool CanDecrease => Quantity > 1;

    public bool CanIncrease => Quantity < Item.MaxQuantity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation))]
    private int? _locationId;

    public bool HasLocation => LocationId is not null;

    /// <summary>"Garage › Shelf 2": where it is, all the way down, since "Shelf 2" alone can be in any room.</summary>
    [ObservableProperty]
    private string _locationPath = string.Empty;

    /// <summary>In the phone's time zone, unlike the stored one: the page shows it as a date.</summary>
    [ObservableProperty]
    private DateTime _createdAt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTags))]
    private ObservableCollection<Tag> _tags = [];

    public bool HasTags => Tags.Count > 0;

    // In display order, primary first — the one the list showed, so the page opens on
    // the photo the user tapped.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhotos))]
    [NotifyPropertyChangedFor(nameof(HasMultiplePhotos))]
    private ObservableCollection<ItemPhoto> _photos = [];

    public bool HasPhotos => Photos.Count > 0;

    // The page dots only earn their space once there is a second photo to swipe to.
    public bool HasMultiplePhotos => Photos.Count > 1;

    /// <summary>
    /// The item was deleted while this page was underneath another one. The page says so
    /// and offers Back rather than popping itself while it is still appearing.
    /// </summary>
    [ObservableProperty]
    private bool _isMissing;

    public ItemDetailViewModel(
        IItemRepository itemRepository,
        ILocationRepository locationRepository,
        IPhotoService photoService,
        PlacePicker placePicker)
    {
        _itemRepository = itemRepository;
        _locationRepository = locationRepository;
        _photoService = photoService;
        _placePicker = placePicker;
    }

    // Shell calls this on the page's BindingContext before the page appears.
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("itemId", out var itemId) &&
            int.TryParse(Convert.ToString(itemId), out var parsedItemId))
        {
            _itemId = parsedItemId;
        }
    }

    // Deliberately has no "already loaded" guard, unlike the edit form: there is
    // nothing in progress here to protect, and re-reading on every appearance is what
    // makes the page show an edit the moment the form pops back to it.
    [RelayCommand]
    private Task LoadAsync() => ExclusiveAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        if (_isDeleted)
            return;

        try
        {
            var item = await _itemRepository.GetByIdAsync(_itemId);
            IsMissing = item is null;
            if (item is null)
                return;

            Name = item.Name;
            Description = item.Description;
            Quantity = item.Quantity;
            CreatedAt = item.CreatedAt.ToLocalTime();
            Photos = new ObservableCollection<ItemPhoto>(item.Photos.OrderBy(p => p.SortOrder));
            Tags = new ObservableCollection<Tag>(item.Tags.OrderBy(t => t.Name));

            LocationId = item.LocationId;
            LocationPath = item.LocationId is int locationId
                ? string.Join(" › ", (await _locationRepository.GetPathAsync(locationId)).Select(l => l.Name))
                : string.Empty;
        }
        catch (Exception ex)
        {
            // The page calls this from OnAppearing, an async void handler, where an
            // exception would take the app down.
            await Shell.Current.DisplayAlertAsync(
                AppResources.Item_CouldNotOpen, $"{AppResources.Error_GoBackAndTryAgain}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
    }

    // Concurrent, so every tap counts: by default a command ignores taps while its last
    // run is still going, and a quick +++ would add one. The gate queues the writes.
    [RelayCommand(CanExecute = nameof(CanIncrease), AllowConcurrentExecutions = true)]
    private Task IncreaseQuantityAsync() => SaveQuantityAsync(Quantity + 1);

    [RelayCommand(CanExecute = nameof(CanDecrease), AllowConcurrentExecutions = true)]
    private Task DecreaseQuantityAsync() => SaveQuantityAsync(Quantity - 1);

    // The number changes at once and the write follows. Each write sends the latest
    // value, so taps that queue up behind a slow one still end on what the user sees.
    private async Task SaveQuantityAsync(int quantity)
    {
        Quantity = quantity;

        // The label's description only refreshes when focus returns to it, so the
        // change is spoken here.
        SemanticScreenReader.Announce(Loc.Format(AppResources.Item_QuantityValue, Quantity));

        await ExclusiveAsync(async () =>
        {
            try
            {
                if (!await _itemRepository.SetQuantityAsync(_itemId, Quantity))
                    IsMissing = true;
            }
            catch (Exception ex)
            {
                // The failed write changed nothing, so this reload shows the saved value.
                await Shell.Current.DisplayAlertAsync(
                    AppResources.Item_CouldNotChangeQuantity, $"{AppResources.Item_QuantityReverted}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
                await LoadCoreAsync();
            }
        });
    }

    // To that location's page, popping back to it when it is already underneath.
    [RelayCommand]
    private Task OpenLocationAsync() => LeaveAsync(() => PlaceNavigation.ShowAsync(LocationId));

    [RelayCommand]
    private Task BackAsync() => LeaveAsync(() => Shell.Current.GoToAsync(".."));

    [RelayCommand]
    private Task EditAsync() => LeaveAsync(() => Shell.Current.GoToAsync($"edititem?itemId={_itemId}"));

    [RelayCommand]
    private Task MoveAsync() => LeaveAsync(async () =>
    {
        var pick = await _placePicker.PickAsync(new PlacePickRequest(
            AppResources.Item_MoveTitle,
            HasLocation ? Loc.Format(AppResources.Item_MoveSubject, Name, LocationPath) : Name,
            LocationId,
            AppResources.Item_MoveTo,
            AllowNone: true,
            NoneConfirm: AppResources.Item_MoveToNoLocation));

        if (pick is null || pick.LocationId == LocationId)
            return;

        await ExclusiveAsync(async () =>
        {
            try
            {
                if (!await _itemRepository.MoveAsync(_itemId, pick.LocationId))
                {
                    IsMissing = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                await Shell.Current.DisplayAlertAsync(
                    AppResources.Item_CouldNotMove, $"{AppResources.Item_StillWhereItWas}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
            }

            await LoadCoreAsync();
        });
    });

    // Every way off the page, the picker included, goes through here. One at a time:
    // Move and Edit tapped together must not both go through, or an edit form opened
    // under the picker would save its old location back over the move. A second tap is
    // ignored until the first has finished — for Move, until the picker has closed and
    // the move is written. And only after any quantity save still queued, so the next
    // page reads what the user last saw.
    private async Task LeaveAsync(Func<Task> leave)
    {
        if (_isLeaving)
            return;

        _isLeaving = true;
        try
        {
            await _gate.WaitAsync();
            _gate.Release();
            await leave();
        }
        finally
        {
            _isLeaving = false;
        }
    }

    private async Task ExclusiveAsync(Func<Task> work)
    {
        await _gate.WaitAsync();
        try
        {
            await work();
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand]
    private async Task ShowActionsAsync()
    {
        var move = AppResources.Common_Move;
        var delete = AppResources.Item_Delete;

        var choice = await Shell.Current.DisplayActionSheetAsync(Name, AppResources.Common_Cancel, delete, move);
        if (choice == move)
            await MoveAsync();
        else if (choice == delete)
            await LeaveAsync(() => ExclusiveAsync(DeleteAsync));
    }

    private async Task DeleteAsync()
    {
        var confirm = await Shell.Current.DisplayAlertAsync(
            AppResources.Item_DeleteTitle,
            Loc.Format(AppResources.Item_DeleteConfirm, Name),
            AppResources.Common_Delete,
            AppResources.Common_Cancel);

        if (!confirm)
            return;

        // Read before the delete: the rows go with the item by cascade, and the
        // files they name are ours to remove once that write has succeeded.
        var fileNames = Photos.Select(p => p.FileName).ToList();

        try
        {
            await _itemRepository.DeleteAsync(_itemId);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                AppResources.Item_CouldNotDelete, $"{AppResources.Error_TryAgainInAMoment}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
            return;
        }

        await _photoService.DeleteAllAsync(fileNames);

        _isDeleted = true;

        // Back to the list, which reloads as it reappears and so drops the row itself.
        await Shell.Current.GoToAsync("..");
    }
}
