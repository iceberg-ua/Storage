using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Storage.App.Services;
using Storage.Core.Models;
using Storage.Core.Repositories;
using Storage.Core.Services;
using StorageLocation = Storage.Core.Models.Location;
using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

// Backs both "add" and "edit" for an item. The edit page binds it directly and is pushed
// with the "itemId" to edit; the create page reaches it through CreateViewModel, which
// leaves it in add mode and preselects a location with PreselectLocation.
public partial class AddItemViewModel : ObservableObject, IQueryAttributable
{
    private const int MaxSuggestions = 5;

    // A product rule, not a schema one: the database is happy to join an item to any
    // number of tags, but a row in the list only has space for a handful.
    public const int MaxTagsPerItem = 5;

    // Also a product rule. Ten is enough to show an item from every side and catch its
    // label, and it keeps one item's share of device storage bounded.
    public const int MaxPhotosPerItem = 10;

    private readonly IItemRepository _itemRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly PlacePicker _placePicker;
    private readonly ITagRepository _tagRepository;
    private readonly IPhotoService _photoService;

    // Every tag in the database, for autocomplete and for reusing the casing and
    // colour a tag is already stored under.
    private List<Tag> _allTags = [];

    private int _itemId;
    private int? _preselectedLocationId;
    private bool _isLoaded;

    // What the DB holds right now, in order. Anything in Photos that is not in here is
    // uncommitted, which is what tells us which files to delete on save.
    private List<string> _savedPhotoFileNames = [];

    // Every file this edit has written, whether it is still in Photos or not: a photo
    // that was taken and then removed has already cost a file on disk.
    private readonly HashSet<string> _stagedPhotoFileNames = new(StringComparer.OrdinalIgnoreCase);

    // Photos handed to the form that it adds on its next load: the one the camera page
    // just took, or the set the Snap flow took before the form opened.
    private readonly List<string> _capturedPhotoFileNames = [];

    // Reconciliation runs when the page is left, not from any one exit handler, so
    // every route out is covered by construction. These two say when "left" is real:
    // the page also disappears when a photo source or the place picker is put on top of
    // it, and there is nothing to discard once a save has committed.
    private bool _isCovered;
    private bool _isCommitted;

    /// <summary>True while the camera page, the gallery picker or the place picker covers the form.</summary>
    public bool IsCovered => _isCovered;

    [ObservableProperty]
    private string _name = string.Empty;

    public FieldError NameError { get; } = new();

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private int _quantity = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedLocationPath))]
    private StorageLocation? _selectedLocation;

    /// <summary>"Garage › Shelf 2", or "No location": the whole way down, since two shelves can share a name.</summary>
    public string SelectedLocationPath
    {
        get
        {
            if (SelectedLocation is null)
                return AppResources.Common_NoLocation;

            return LocationPath.Of(SelectedLocation.Id, _locations.ToDictionary(l => l.Id));
        }
    }

    // Every location, for turning the picked id into a row and the row into a path.
    // Nothing binds it: the form shows only the chosen one.
    private List<StorageLocation> _locations = [];

    [ObservableProperty]
    private ObservableCollection<Tag> _itemTags = [];

    public bool CanAddMoreTags => ItemTags.Count < MaxTagsPerItem;

    public bool IsAtTagLimit => !CanAddMoreTags;

    /// <summary>"· 2 of 5", after the Tags label; empty until there is a tag.</summary>
    public string TagCountText => ItemTags.Count switch
    {
        0 => string.Empty,
        _ when IsAtTagLimit => Loc.Format(AppResources.ItemForm_TagCountFull, ItemTags.Count, MaxTagsPerItem),
        _ => Loc.Format(AppResources.ItemForm_TagCount, ItemTags.Count, MaxTagsPerItem)
    };

    [ObservableProperty]
    private string _tagInput = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTagSuggestions))]
    private ObservableCollection<Tag> _tagSuggestions = [];

    public bool HasTagSuggestions => TagSuggestions.Count > 0;

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private string _pageTitle = AppResources.Common_NewItem;

    // The photo strip, in display order. The first is the primary — the one the item
    // list shows — so ordering the set and choosing the primary are one gesture.
    [ObservableProperty]
    private ObservableCollection<PhotoSlot> _photos = [];

    public bool HasPhotos => Photos.Count > 0;

    public bool CanAddMorePhotos => Photos.Count < MaxPhotosPerItem;

    public bool IsAtPhotoLimit => !CanAddMorePhotos;

    /// <summary>The line under the photo strip: how many, and what the heart means.</summary>
    public string PhotoCountText => Photos.Count switch
    {
        0 => Loc.Format(AppResources.ItemForm_PhotosNone, MaxPhotosPerItem),
        1 => Loc.Format(AppResources.ItemForm_PhotosOne, MaxPhotosPerItem),
        _ when IsAtPhotoLimit => Loc.Format(AppResources.ItemForm_PhotosFull, Photos.Count, MaxPhotosPerItem),
        _ => Loc.Format(AppResources.ItemForm_PhotosSome, Photos.Count, MaxPhotosPerItem)
    };

    public AddItemViewModel(
        IItemRepository itemRepository,
        ILocationRepository locationRepository,
        ITagRepository tagRepository,
        IPhotoService photoService,
        PlacePicker placePicker)
    {
        _itemRepository = itemRepository;
        _locationRepository = locationRepository;
        _tagRepository = tagRepository;
        _photoService = photoService;
        _placePicker = placePicker;

        // Reassigned through the properties on purpose. A field initializer writes the
        // backing field directly, so the generated setter never runs and the collection
        // it created is never handed to OnPhotosChanged / OnItemTagsChanged — which is
        // where the CollectionChanged subscriptions are made. On the edit form the load
        // replaces both collections and hides that; on a *new* item nothing ever does,
        // and the strip would show no primary badge and two dead reorder arrows.
        Photos = [];
        ItemTags = [];
    }

    // The edit page's entry point: Shell calls this on its BindingContext with the
    // "itemId" to edit, and again when the camera pops back with a "photoFileName".
    // The create page does not go through here; it uses the two methods below.
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("itemId", out var itemId) &&
            int.TryParse(Convert.ToString(itemId), out var parsedItemId))
        {
            _itemId = parsedItemId;
        }

        if (query.TryGetValue("photoFileName", out var photoFileName) &&
            Convert.ToString(photoFileName) is { Length: > 0 } capturedFileName)
        {
            AcceptCapturedPhoto(capturedFileName);
        }

        IsEditMode = _itemId != 0;
        PageTitle = IsEditMode ? AppResources.ItemForm_EditTitle : AppResources.Common_NewItem;

        // Shell keeps the query and sends it again whenever a page on top pops, so without
        // this the camera's photo would come back each time the place picker closes.
        query.Clear();
    }

    /// <summary>The location a new item starts in. Applied on the first load.</summary>
    public void PreselectLocation(int? locationId) => _preselectedLocationId = locationId;

    /// <summary>
    /// A photo the camera page handed back. Added on the next load rather than here, so
    /// the add can be awaited.
    /// </summary>
    public void AcceptCapturedPhoto(string fileName) => _capturedPhotoFileNames.Add(fileName);

    /// <summary>The photos the Snap flow took, in order; the first becomes the primary.</summary>
    public void AcceptCapturedPhotos(IEnumerable<string> fileNames) => _capturedPhotoFileNames.AddRange(fileNames);

    [RelayCommand]
    private async Task LoadAsync()
    {
        // We are back on this page, so the camera round-trip is over either way.
        _isCovered = false;

        // Taken off the list before they are added, so a load running again meanwhile
        // cannot add the same photo twice.
        var captured = _capturedPhotoFileNames.ToList();
        _capturedPhotoFileNames.Clear();
        foreach (var fileName in captured)
            await AddPhotoAsync(fileName);

        // OnAppearing fires again when a pushed page is popped — don't discard edits in progress.
        if (_isLoaded)
            return;

        _isLoaded = true;

        _locations = (await _locationRepository.GetAllAsync()).ToList();

        var tags = await _tagRepository.GetAllAsync();
        _allTags = tags.ToList();

        if (IsEditMode)
        {
            var item = await _itemRepository.GetByIdAsync(_itemId);
            if (item is null)
            {
                await Shell.Current.DisplayAlertAsync(null, AppResources.Item_Gone, AppResources.Common_OK);
                await Shell.Current.GoToAsync("..");
                return;
            }

            Name = item.Name;
            Description = item.Description ?? string.Empty;
            Quantity = item.Quantity;
            SelectedLocation = _locations.FirstOrDefault(l => l.Id == item.LocationId);
            ItemTags = new ObservableCollection<Tag>(item.Tags.OrderBy(t => t.Name));

            _savedPhotoFileNames = item.Photos.OrderBy(p => p.SortOrder).Select(p => p.FileName).ToList();

            // The gallery button works before this load finishes. A photo picked in that
            // window goes after the saved ones, as it would have a moment later.
            var pickedEarly = Photos.Select(p => p.FileName).ToList();
            ResetPhotosTo(_savedPhotoFileNames);
            foreach (var fileName in pickedEarly)
                await AddPhotoAsync(fileName);
        }
        else if (_preselectedLocationId is int preselected)
        {
            SelectedLocation = _locations.FirstOrDefault(l => l.Id == preselected);
        }
    }

    // The place picker, not a flat list: a flat list cannot tell two "Shelf 2"s apart,
    // and gets long once locations nest. The form's LoadAsync runs again as the picker
    // closes, but returns early, so nothing typed is lost.
    [RelayCommand]
    private async Task PickLocationAsync()
    {
        // The picker covers the page, which then disappears; without this the form would
        // take that as being left and throw away the photos taken on it.
        _isCovered = true;
        try
        {
            var pick = await _placePicker.PickAsync(new PlacePickRequest(
                AppResources.Pick_ChooseLocation,
                string.IsNullOrWhiteSpace(Name) ? null : Name.Trim(),
                SelectedLocation?.Id,
                AppResources.Pick_Use,
                AllowNone: true));

            if (pick is null)
                return;

            // The picker reads the locations afresh, so it can offer one added since this
            // form loaded its list; reload once rather than call that "no location".
            if (pick.LocationId is int id && _locations.All(l => l.Id != id))
                _locations = (await _locationRepository.GetAllAsync()).ToList();

            SelectedLocation = _locations.FirstOrDefault(l => l.Id == pick.LocationId);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                AppResources.ItemForm_CouldNotSetLocation, $"{AppResources.Error_TryAgainInAMoment}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
        finally
        {
            _isCovered = false;
        }
    }

    // The collection is replaced wholesale on load and mutated by the add/remove
    // commands, so the limit is tracked from the collection itself rather than from
    // every call site that could change it.
    partial void OnItemTagsChanged(ObservableCollection<Tag>? oldValue, ObservableCollection<Tag> newValue)
    {
        if (oldValue is not null)
            oldValue.CollectionChanged -= OnItemTagsCollectionChanged;

        newValue.CollectionChanged += OnItemTagsCollectionChanged;
        NotifyTagLimitChanged();
    }

    private void OnItemTagsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        NotifyTagLimitChanged();

    private void NotifyTagLimitChanged()
    {
        OnPropertyChanged(nameof(CanAddMoreTags));
        OnPropertyChanged(nameof(IsAtTagLimit));
        OnPropertyChanged(nameof(TagCountText));
    }

    // The same arrangement for photos, which three commands mutate and which are
    // restored wholesale on load and on an abandoned edit.
    partial void OnPhotosChanged(ObservableCollection<PhotoSlot>? oldValue, ObservableCollection<PhotoSlot> newValue)
    {
        if (oldValue is not null)
            oldValue.CollectionChanged -= OnPhotosCollectionChanged;

        newValue.CollectionChanged += OnPhotosCollectionChanged;
        NotifyPhotosChanged();
    }

    private void OnPhotosCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        NotifyPhotosChanged();

    private void NotifyPhotosChanged()
    {
        OnPropertyChanged(nameof(HasPhotos));
        OnPropertyChanged(nameof(CanAddMorePhotos));
        OnPropertyChanged(nameof(IsAtPhotoLimit));
        OnPropertyChanged(nameof(PhotoCountText));

        // Which photo is primary is a fact about position — restamped here rather
        // than worked out in the template.
        for (var i = 0; i < Photos.Count; i++)
            Photos[i].IsPrimary = i == 0;
    }

    // The message has done its job once the user starts typing a name.
    partial void OnNameChanged(string value) => NameError.Clear();

    // Typing filters the tags already in the database down to what is worth offering.
    partial void OnTagInputChanged(string value)
    {
        var input = value.Trim();

        TagSuggestions = input.Length == 0 || IsAtTagLimit
            ? []
            : new ObservableCollection<Tag>(
                _allTags
                    .Where(t => t.Name.Contains(input, StringComparison.OrdinalIgnoreCase))
                    .Where(t => !IsAlreadyOnItem(t.Name))
                    .Take(MaxSuggestions));
    }

    [RelayCommand]
    private void AddTag() => AddTagName(TagInput);

    [RelayCommand]
    private void SelectSuggestion(Tag tag) => AddTagName(tag.Name);

    [RelayCommand]
    private void RemoveTag(Tag tag) => ItemTags.Remove(tag);

    private void AddTagName(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return;

        if (!IsAlreadyOnItem(trimmed))
        {
            // The entry is disabled at the limit, so this is the backstop for the
            // paths that don't go through it — a suggestion tap, or the pending
            // input swept up on save.
            if (IsAtTagLimit)
            {
                TagInput = string.Empty;
                return;
            }

            // Reuse the tag already stored under this name, so the chips can't show
            // "Tools" and "tools" as two different things, and so an existing tag
            // keeps its colour instead of appearing in a new one.
            var known = _allTags.FirstOrDefault(t => string.Equals(t.Name, trimmed, StringComparison.OrdinalIgnoreCase));

            if (known is null)
            {
                // Detached, for display only — SetItemTagsAsync creates the real row
                // on save. The colour is picked the same way it will be there, so the
                // chip doesn't change colour under the user once saved.
                known = new Tag { Name = trimmed, Color = TagPalette.ForIndex(_allTags.Count) };

                // Known from here on, so retyping it in another case during this edit
                // lands on the same tag rather than making a second chip.
                _allTags.Add(known);
            }

            ItemTags.Add(known);
        }

        // Clearing the input also empties the suggestion list, via OnTagInputChanged.
        TagInput = string.Empty;
    }

    private bool IsAlreadyOnItem(string name) =>
        ItemTags.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private async Task TakePhotoAsync()
    {
        if (IsAtPhotoLimit)
            return;

        // The page is about to disappear because it is being covered, not left.
        _isCovered = true;
        await Shell.Current.GoToAsync("camera");
    }

    [RelayCommand]
    private async Task ChooseFromGalleryAsync()
    {
        if (IsAtPhotoLimit)
            return;

        // The system picker covers the page too, and a covered page is not always
        // distinguishable from a left one. Cleared here rather than in LoadAsync,
        // because a page that was only covered may never come back through it.
        _isCovered = true;
        try
        {
            var fileName = await _photoService.PickFromGalleryAsync();
            if (fileName is not null)
                await AddPhotoAsync(fileName);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                AppResources.Error_CouldNotImportPhoto, $"{AppResources.Error_TryDifferentImage}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
        finally
        {
            _isCovered = false;
        }
    }

    [RelayCommand]
    private void RemovePhoto(PhotoSlot photo)
    {
        // The file stays on disk until the edit is resolved: a removal that is then
        // cancelled has to be able to put the photo back.
        Photos.Remove(photo);
    }

    // Promotion, not a flag: the primary is simply the first of the set, so "show this
    // one in the list" and "put it first" are the same move — and hearting a photo is
    // also how the set is ordered, since it moves that one to the front.
    [RelayCommand]
    private void MakePrimary(PhotoSlot photo)
    {
        var index = Photos.IndexOf(photo);
        if (index > 0)
            Photos.Move(index, 0);
    }

    [RelayCommand]
    private async Task SaveItemAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            NameError.Show(AppResources.ItemForm_NameRequired);
            return;
        }

        if (Quantity < 1)
            Quantity = 1;

        var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();

        // A tag half-typed in the entry counts as intended — saving shouldn't
        // silently drop it just because return was never pressed.
        AddTagName(TagInput);

        var photoFileNames = Photos.Select(p => p.FileName).ToList();

        int savedItemId;

        if (IsEditMode)
        {
            var item = await _itemRepository.GetByIdAsync(_itemId);
            if (item is null)
            {
                await Shell.Current.DisplayAlertAsync(null, AppResources.Item_Gone, AppResources.Common_OK);
                await Shell.Current.GoToAsync("..");
                return;
            }

            item.Name = Name.Trim();
            item.Description = description;
            item.Quantity = Quantity;
            item.LocationId = SelectedLocation?.Id;

            await _itemRepository.UpdateAsync(item);
            savedItemId = item.Id;
        }
        else
        {
            var added = await _itemRepository.AddAsync(new Item
            {
                Name = Name.Trim(),
                Description = description,
                Quantity = Quantity,
                LocationId = SelectedLocation?.Id
            });

            savedItemId = added.Id;
        }

        // Tags are written separately: the new item needs its id first, and the
        // repository resolves each name to a shared row rather than storing text.
        await _tagRepository.SetItemTagsAsync(savedItemId, ItemTags.Select(t => t.Name));

        // Photos too, for the first of those reasons, and because their order is a
        // property of the set rather than of any one row.
        await _itemRepository.SetItemPhotosAsync(savedItemId, photoFileNames);

        // Only now are the dropped files safe to remove: everything this edit started
        // with or wrote, that the item no longer references.
        await _photoService.DeleteAllAsync(
            _savedPhotoFileNames
                .Concat(_stagedPhotoFileNames)
                .Except(photoFileNames, StringComparer.OrdinalIgnoreCase)
                .ToList());

        _savedPhotoFileNames = photoFileNames;
        _stagedPhotoFileNames.Clear();
        _isCommitted = true;

        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        // Just navigate. Photos are reconciled on the way out, so this handler does
        // not have to remember to — and neither does any exit route added later.
        await Shell.Current.GoToAsync("..");
    }

    /// <summary>
    /// Called when the page is leaving. Anything captured during this edit and never
    /// saved is an orphan from here on.
    /// </summary>
    public async Task ReconcilePhotosOnLeaveAsync()
    {
        if (_isCovered || _isCommitted)
            return;

        // Nothing was committed, so every file this edit wrote goes — including the
        // ones still on screen, which the item never actually gained.
        await _photoService.DeleteAllAsync(
            _stagedPhotoFileNames
                .Except(_savedPhotoFileNames, StringComparer.OrdinalIgnoreCase)
                .ToList());

        _stagedPhotoFileNames.Clear();
        ResetPhotosTo(_savedPhotoFileNames);
    }

    private async Task AddPhotoAsync(string fileName)
    {
        // Already in the strip. Checked before the limit, which deletes the file it turns
        // away: here that would be the file of a photo the form still shows.
        if (Photos.Any(p => string.Equals(p.FileName, fileName, StringComparison.OrdinalIgnoreCase)))
            return;

        if (IsAtPhotoLimit)
        {
            // Every control that leads here is disabled at the limit, so this is the
            // backstop for a file that arrived anyway — and it is already written, so
            // dropping it on the floor would leak it until the next launch sweep.
            await _photoService.DeleteAsync(fileName);
            await Shell.Current.DisplayAlertAsync(AppResources.Photos_TooMany, Loc.Format(AppResources.Photos_Limit, MaxPhotosPerItem), AppResources.Common_OK);
            return;
        }

        _stagedPhotoFileNames.Add(fileName);
        Photos.Add(CreateSlot(fileName));
    }

    private void ResetPhotosTo(IEnumerable<string> fileNames) =>
        Photos = new ObservableCollection<PhotoSlot>(fileNames.Select(CreateSlot));

    // The strip shows 84 px tiles, so the small copy.
    private PhotoSlot CreateSlot(string fileName) =>
        new(fileName, _photoService.GetThumbnailPath(fileName) is string path ? ImageSource.FromFile(path) : null);
}
