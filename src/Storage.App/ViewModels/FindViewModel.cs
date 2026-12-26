using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Storage.App.Services;
using Storage.Core.Data;
using Storage.Core.Models;
using Storage.Core.Repositories;
using StorageLocation = Storage.Core.Models.Location;
using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

/// <summary>An item in the results: the name split around the match, so the match can be highlighted.</summary>
public sealed record FindItemRow(Item Item, string Before, string Match, string After, string Path)
{
    public bool HasPath => Path.Length > 0;
    public bool ShowQuantity => Item.Quantity > 1;
    public string Description => HasPath ? Loc.Format(AppResources.Find_ResultIn, Item.Name, Path) : Item.Name;
}

/// <summary>A location in the results, with where it sits.</summary>
public sealed record FindPlaceRow(StorageLocation Location, string Before, string Match, string After, string Path)
{
    public bool HasPath => Path.Length > 0;
    public string Description => HasPath ? Loc.Format(AppResources.Find_ResultIn, Location.Name, Path) : Location.Name;
}

/// <summary>A filter offered while typing: "tag: Car" or "in: Shelf · Garage".</summary>
public sealed record FindSuggestion(string Label, int? TagId, int? LocationId);

/// <summary>A search the user ran and opened a result from, kept on the device to run again.</summary>
public sealed record RecentSearch(string Text, int? PlaceId, string? PlaceName, int[] TagIds, string[] TagNames)
{
    public string Label => string.Join(" · ",
        new[] { PlaceName is null ? null : Loc.Format(AppResources.Find_InFilter, PlaceName) }
            .Concat(TagNames.Select(t => Loc.Format(AppResources.Find_TagFilter, t)))
            .Append(Text.Length > 0 ? Text : null)
            .OfType<string>());
}

/// <summary>A filter in a recent search's row: "in: Garage" in the soft accent, or a tag in its own colour.</summary>
public sealed record RecentChip(string Label, string? TagColor)
{
    public bool IsPlace => TagColor is null;
    public bool IsTag => TagColor is not null;
}

/// <summary>A recent search as a row: its filters as chips, then the text; divided from the row above but the first.</summary>
public sealed record RecentRow(RecentSearch Search, IReadOnlyList<RecentChip> Chips, bool IsFirst)
{
    public bool HasDivider => !IsFirst;
    public bool HasChips => Chips.Count > 0;
    public bool HasText => Search.Text.Length > 0;
}

/// <summary>
/// The Find page: one search box with filter chips — "in:" a place, which reaches
/// everything inside it, and "tag:" one or more tags, which all have to hold — and the
/// results as Items | Places. It replaces the switches and scope buttons the lists used
/// to carry. With nothing typed and no filter, Items lists the whole inventory under
/// recent searches and the tags to browse by, and Places lists every location.
/// </summary>
public partial class FindViewModel : ObservableObject, IQueryAttributable
{
    private const int MaxRecent = 5;
    private const int MaxSuggestions = 3;
    private const string RecentKey = "find.recent";

    private readonly IItemRepository _itemRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly ITagRepository _tagRepository;
    private readonly PlacePicker _placePicker;
    private readonly LocationDeletion _deletion;
    private readonly SearchDebounce _debounce = new();

    private Dictionary<int, StorageLocation> _locationsById = [];
    private List<Tag> _allTags = [];
    private bool _focusRequested;
    private bool _skipDebounce;
    private int? _pendingPlaceId;
    private int? _pendingTagId;
    private bool _searchRequested;
    private readonly LoadTracker _loads;

    // Each search gets a number; a slower, older one that finishes after a newer one
    // started does not overwrite its results. A page loaded for an older search is
    // dropped the same way.
    private int _searchVersion;

    // The item list comes a page at a time, the next one asked for as it scrolls near
    // the end: at rest it is the whole inventory.
    private const int PageSize = 50;

    // Moves each time a search swaps in a new list. A page is checked against this, not
    // _searchVersion: a search counts itself in before its awaits, while the paging state
    // below still describes the old list, so a page asked for in between would pass that
    // check with the old query and land in the new list.
    private int _pageGeneration;
    private ItemQuery? _pagedQuery;
    private string _pagedTerm = string.Empty;
    private int _itemsLoaded;
    private bool _hasMoreItems;
    private bool _loadingMoreItems;

    // What the shown results were searched for, so a result opened before the debounce
    // has run the newest text is remembered with the search that actually found it.
    private RecentSearch? _shownSearch;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasText))]
    private string _text = string.Empty;

    /// <summary>Shows the box's own clear button.</summary>
    public bool HasText => Text.Length > 0;

    /// <summary>The "in:" filter, or null for everywhere.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlaceFilter))]
    [NotifyPropertyChangedFor(nameof(PlaceFilterLabel))]
    private StorageLocation? _placeFilter;

    public bool HasPlaceFilter => PlaceFilter is not null;

    public string PlaceFilterLabel => PlaceFilter is null ? string.Empty : Loc.Format(AppResources.Find_InFilter, PlaceFilter.Name);

    public ObservableCollection<Tag> TagFilters { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowingPlaces))]
    [NotifyPropertyChangedFor(nameof(ShowSegment))]
    [NotifyPropertyChangedFor(nameof(ItemsTabDescription))]
    [NotifyPropertyChangedFor(nameof(PlacesTabDescription))]
    private bool _showingItems = true;

    public bool ShowingPlaces => !ShowingItems;

    /// <summary>Nothing typed and no filter: recent searches and tags lead the whole inventory.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSegment))]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    private bool _isIdle = true;

    public bool IsSearching => !IsIdle;

    /// <summary>
    /// Items | Places. At rest on Items the page is recent searches, tags and then
    /// everything, as in the mockup, with no switch; Places at rest (from the Locations
    /// tab's search) keeps it, so there is a way back.
    /// </summary>
    public bool ShowSegment => !IsIdle || ShowingPlaces;

    /// <summary>The "Add filter" row: an in: chip to add, or filters matching the text.</summary>
    [ObservableProperty]
    private bool _showAddFilter;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private ObservableCollection<FindItemRow> _itemResults = [];

    [ObservableProperty]
    private ObservableCollection<FindPlaceRow> _placeResults = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ItemsTabDescription))]
    private string _itemsTabText = AppResources.Find_Items;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlacesTabDescription))]
    private string _placesTabText = AppResources.Tab_Locations;

    // The segment's selection is only colour and weight; a screen reader hears it here.
    public string ItemsTabDescription => ShowingItems ? Loc.Format(AppResources.Common_Selected, ItemsTabText) : ItemsTabText;

    public string PlacesTabDescription => ShowingPlaces ? Loc.Format(AppResources.Common_Selected, PlacesTabText) : PlacesTabText;

    /// <summary>"3 more outside Garage — search everywhere", or empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOutside))]
    private string _outsideText = string.Empty;

    public bool HasOutside => OutsideText.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestions))]
    private ObservableCollection<FindSuggestion> _suggestions = [];

    public bool HasSuggestions => Suggestions.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecent))]
    private ObservableCollection<RecentRow> _recent = [];

    public bool HasRecent => Recent.Count > 0;

    /// <summary>Every tag with how many items carry it, as on the Tags tab.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBrowseTags))]
    private ObservableCollection<TagRow> _browseTags = [];

    public bool HasBrowseTags => BrowseTags.Count > 0;

    [ObservableProperty]
    private string _emptyText = string.Empty;

    [ObservableProperty]
    private string _placesEmptyText = string.Empty;

    /// <summary>Pushed from a location's page or the Locations tab, so it shows its own Back.</summary>
    [ObservableProperty]
    private bool _isPushed;

    public FindViewModel(
        IItemRepository itemRepository,
        ILocationRepository locationRepository,
        ITagRepository tagRepository,
        PlacePicker placePicker,
        LocationDeletion deletion,
        DataChanges changes)
    {
        _itemRepository = itemRepository;
        _locationRepository = locationRepository;
        _tagRepository = tagRepository;
        _placePicker = placePicker;
        _deletion = deletion;
        _loads = new LoadTracker(changes);
    }

    // "reset" starts afresh (the tab page lives on between visits), "in" sets a location,
    // "tag" a tag filter, "tab=places" opens on Locations, "focus" puts the caret in the box,
    // "pushed" shows Back.
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        // Each of these changes what to search for, so the next appearance searches again
        // even when nothing in the database changed.
        if (query.ContainsKey("reset"))
        {
            Reset();
            _searchRequested = true;
        }
        if (query.TryGetValue("in", out var place) && int.TryParse(Convert.ToString(place), out var placeId))
        {
            _pendingPlaceId = placeId;
            _searchRequested = true;
        }
        if (query.TryGetValue("tag", out var tagValue) && int.TryParse(Convert.ToString(tagValue), out var tagId))
        {
            _pendingTagId = tagId;
            _searchRequested = true;
        }
        if (query.TryGetValue("tab", out var tab))
            ShowingItems = Convert.ToString(tab) != "places";
        if (query.ContainsKey("focus"))
            _focusRequested = true;
        if (query.ContainsKey("pushed"))
            IsPushed = true;

        query.Clear();
    }

    private void Reset()
    {
        SetTextQuietly(string.Empty);
        PlaceFilter = null;
        TagFilters.Clear();
        ShowingItems = true;
    }

    /// <summary>True once after the box was asked for; the page then focuses it.</summary>
    public bool TakeFocusRequest()
    {
        var requested = _focusRequested;
        _focusRequested = false;
        return requested;
    }

    /// <summary>
    /// Every appearance. Reads again only if something was saved since the last read, so
    /// an item edited or added elsewhere shows as it now is and a plain tab switch costs
    /// nothing. A place, tag or reset asked for by another page is applied either way.
    /// </summary>
    public Task AppearAsync()
    {
        if (_loads.IsStale || _searchRequested)
            return LoadAsync(reread: _loads.IsStale);

        // Recent searches live in Preferences, which no database write moves, and a Find
        // pushed from Tags or Locations adds to them and clears them. Cheap to re-read:
        // pruning uses the locations and tags already loaded.
        Recent = RecentRows(PrunedRecent());
        return Task.CompletedTask;
    }

    // Pull to refresh, and after a delete from here: always from the database.
    private Task ReloadAsync() => LoadAsync(reread: true);

    private async Task LoadAsync(bool reread)
    {
        var version = _loads.Start();
        _searchRequested = false;
        try
        {
            if (reread)
            {
                _locationsById = (await _locationRepository.GetAllAsync()).ToDictionary(l => l.Id);
                var tagCounts = (await _tagRepository.GetAllWithItemCountsAsync())
                    .OrderBy(t => t.Tag.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                _allTags = tagCounts.Select(t => t.Tag).ToList();
                // Most used first, as on the Tags tab; the sort is stable, so name breaks ties.
                BrowseTags = new ObservableCollection<TagRow>(tagCounts
                    .OrderByDescending(t => t.ItemCount)
                    .Select(t => new TagRow(t.Tag, t.ItemCount, IsFirst: false)));
            }

            Recent = RecentRows(PrunedRecent());

            if (_pendingPlaceId is int id)
            {
                _pendingPlaceId = null;
                PlaceFilter = _locationsById.GetValueOrDefault(id);
                if (PlaceFilter is null)
                    await Shell.Current.DisplayAlertAsync(null, AppResources.Find_LocationGone, AppResources.Common_OK);
            }

            if (_pendingTagId is int tagId)
            {
                _pendingTagId = null;
                if (_allTags.FirstOrDefault(t => t.Id == tagId) is { } tag)
                {
                    if (TagFilters.All(t => t.Id != tag.Id))
                        TagFilters.Add(tag);
                    ShowingItems = true;
                }
                else
                {
                    await Shell.Current.DisplayAlertAsync(null, AppResources.Find_TagGone, AppResources.Common_OK);
                }
            }

            if (reread)
                RefreshFilters();
        }
        catch (Exception ex)
        {
            _searchRequested = true;
            await ShowFailureAsync(ex);
            return;
        }

        // Counted as done only once the search went through too, so a failed one, after
        // a reread or after a reset, place or tag asked for, is tried again on the next
        // appearance.
        if (!await SearchAsync())
            _searchRequested = true;
        else if (reread)
            _loads.Loaded(version);
    }

    // The chips hold the instances read when they were set. Re-read them, so a rename
    // shows, and drop any deleted since: a filter on something gone matches nothing.
    private void RefreshFilters()
    {
        if (PlaceFilter is not null)
            PlaceFilter = _locationsById.GetValueOrDefault(PlaceFilter.Id);

        var fresh = TagFilters
            .Select(t => _allTags.FirstOrDefault(a => a.Id == t.Id))
            .OfType<Tag>()
            .ToList();
        TagFilters.Clear();
        foreach (var tag in fresh)
            TagFilters.Add(tag);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await ReloadAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    partial void OnTextChanged(string value)
    {
        if (!_skipDebounce)
            _debounce.Queue(SearchAsync);
    }

    private void SetTextQuietly(string text)
    {
        _skipDebounce = true;
        Text = text;
        _skipDebounce = false;
    }

    // True only when its results are on screen. False when it failed (and said so), or
    // was overtaken by a newer search, which may yet fail: not known to be done.
    private async Task<bool> SearchAsync()
    {
        var version = ++_searchVersion;
        var term = Text.Trim();
        var place = PlaceFilter;
        var tags = TagFilters.ToList();
        var query = new ItemQuery(term, place?.Id, tags.Select(t => t.Id).ToList());

        try
        {
            var items = await _itemRepository.FindAsync(query, 0, PageSize);

            // A short first page is all of them; only a full one needs counting.
            var total = items.Count < PageSize ? items.Count : await _itemRepository.CountMatchesAsync(query);

            // Tags belong to items, so a tag filter leaves nothing to say about places.
            // With nothing typed and no place, Places lists every location.
            var places = tags.Count == 0
                ? await _locationRepository.FindAsync(term, place?.Id)
                : Array.Empty<StorageLocation>();

            var outside = place is null
                ? 0
                : await _itemRepository.CountMatchesAsync(query with { WithinLocationId = null }) - total;

            if (version != _searchVersion)
                return false;

            IsIdle = term.Length == 0 && place is null && tags.Count == 0;
            _shownSearch = IsIdle
                ? null
                : new RecentSearch(term, place?.Id, place?.Name, tags.Select(t => t.Id).ToArray(), tags.Select(t => t.Name).ToArray());

            ItemResults = new ObservableCollection<FindItemRow>(items.Select(i => ItemRow(i, term)));
            _pageGeneration++;
            _pagedQuery = query;
            _pagedTerm = term;
            _itemsLoaded = items.Count;
            _hasMoreItems = items.Count == PageSize;

            PlaceResults = new ObservableCollection<FindPlaceRow>(places.Select(l => PlaceRow(l, term)));
            ItemsTabText = Loc.Format(AppResources.Find_ItemsCount, total);
            // The dot stays with the word, so a wrapped label reads "Locations ·" over the count.
            PlacesTabText = Loc.Format(AppResources.Find_LocationsCount, places.Count);
            OutsideText = outside > 0 && place is not null
                ? Loc.Format(AppResources.Find_MoreOutside, outside, place.Name)
                : string.Empty;
            Suggestions = new ObservableCollection<FindSuggestion>(SuggestionsFor(term));
            ShowAddFilter = !IsIdle && (Suggestions.Count > 0 || place is null);
            EmptyText = IsIdle
                ? AppResources.Find_NothingStoredYet
                : term.Length > 0 ? Loc.Format(AppResources.Find_NothingMatchesTerm, term) : AppResources.Find_NothingMatchesFilters;
            PlacesEmptyText = tags.Count > 0
                ? AppResources.Find_TagsNotOnLocations
                : IsIdle ? AppResources.Locations_Empty : AppResources.Find_NoLocationMatches;
        }
        catch (Exception ex)
        {
            // The debounce runs this off any handler; an escaping exception would be lost
            // or end the app, and the list would silently stop updating.
            if (version == _searchVersion)
                await ShowFailureAsync(ex);
            return false;
        }

        return true;
    }

    // The list's RemainingItemsThreshold: the next page of the search on screen.
    [RelayCommand]
    private async Task LoadMoreItemsAsync()
    {
        if (_loadingMoreItems || !_hasMoreItems || _pagedQuery is not { } query)
            return;

        _loadingMoreItems = true;
        var generation = _pageGeneration;
        try
        {
            var page = await _itemRepository.FindAsync(query, _itemsLoaded, PageSize);

            // The list it belongs to was replaced while it loaded.
            if (generation != _pageGeneration)
                return;

            _itemsLoaded += page.Count;
            _hasMoreItems = page.Count == PageSize;

            // An item saved since the first page shifts the rest down by one, so the
            // boundary row can come round twice. (One deleted shifts them up and one row
            // is skipped; every edit elsewhere reloads Find when it reappears.)
            var shown = ItemResults.Select(r => r.Item.Id).ToHashSet();
            foreach (var item in page.Where(i => shown.Add(i.Id)))
                ItemResults.Add(ItemRow(item, _pagedTerm));
        }
        catch (Exception ex)
        {
            // Stop asking for this list: the threshold would fire again on every scroll.
            // A newer list is not this one's to switch off.
            if (generation == _pageGeneration)
            {
                _hasMoreItems = false;
                await ShowFailureAsync(ex);
            }
        }
        finally
        {
            _loadingMoreItems = false;
        }
    }

    private FindItemRow ItemRow(Item item, string term)
    {
        var (before, match, after) = Split(item.Name, term);
        return new FindItemRow(item, before, match, after, LocationPathOf(item.LocationId));
    }

    private FindPlaceRow PlaceRow(StorageLocation location, string term)
    {
        var (before, match, after) = Split(location.Name, term);
        return new FindPlaceRow(location, before, match, after, LocationPathOf(location.ParentId));
    }

    // The name around the first match, for the highlight. The match's own length comes
    // from the comparer: under culture rules it need not be the term's ("co­ffee"
    // matches "coffee", a decomposed "é" matches a precomposed one). A match only in the
    // description or a tag leaves the name whole.
    private static (string Before, string Match, string After) Split(string name, string term)
    {
        if (term.Length == 0)
            return (name, string.Empty, string.Empty);

        var at = CultureInfo.CurrentCulture.CompareInfo.IndexOf(name, term, CompareOptions.IgnoreCase, out var length);
        return at < 0
            ? (name, string.Empty, string.Empty)
            : (name[..at], name.Substring(at, length), name[(at + length)..]);
    }

    private string LocationPathOf(int? locationId)
    {
        var names = new List<string>();
        var seen = new HashSet<int>();
        while (locationId is int id && seen.Add(id) && _locationsById.TryGetValue(id, out var location))
        {
            names.Add(location.Name);
            locationId = location.ParentId;
        }

        names.Reverse();
        return string.Join(" › ", names);
    }

    private IEnumerable<FindSuggestion> SuggestionsFor(string term)
    {
        if (term.Length == 0)
            return [];

        var tags = _allTags
            .Where(t => t.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) && TagFilters.All(f => f.Id != t.Id))
            .Take(MaxSuggestions)
            .Select(t => new FindSuggestion(Loc.Format(AppResources.Find_TagFilter, t.Name), t.Id, null));

        // With where it sits, since two shelves can share a name.
        var places = _locationsById.Values
            .Where(l => l.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) && l.Id != PlaceFilter?.Id)
            .OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxSuggestions)
            .Select(l =>
            {
                var parent = LocationPathOf(l.ParentId);
                return new FindSuggestion(parent.Length == 0 ? Loc.Format(AppResources.Find_InFilter, l.Name) : Loc.Format(AppResources.Find_InFilterWithParent, l.Name, parent), null, l.Id);
            });

        return tags.Concat(places);
    }

    // --- Filters ------------------------------------------------------------

    // Picking a suggestion means the typed word was the filter, not a search term.
    [RelayCommand]
    private async Task ApplySuggestionAsync(FindSuggestion suggestion)
    {
        if (suggestion.TagId is int tagId && _allTags.FirstOrDefault(t => t.Id == tagId) is { } tag)
        {
            TagFilters.Add(tag);

            // Tags narrow items only; Places would just be empty.
            ShowingItems = true;
        }
        else if (suggestion.LocationId is int locationId)
        {
            PlaceFilter = _locationsById.GetValueOrDefault(locationId);
        }

        SetTextQuietly(string.Empty);
        await SearchAsync();
    }

    [RelayCommand]
    private async Task AddTagFilterAsync(Tag tag)
    {
        if (TagFilters.Any(t => t.Id == tag.Id))
            return;

        TagFilters.Add(tag);
        ShowingItems = true;
        await SearchAsync();
    }

    [RelayCommand]
    private async Task RemoveTagFilterAsync(Tag tag)
    {
        TagFilters.Remove(tag);
        await SearchAsync();
    }

    // "tag: a tag": every tag not already a filter, to choose one.
    [RelayCommand]
    private async Task PickTagFilterAsync()
    {
        var choices = _allTags.Where(t => TagFilters.All(f => f.Id != t.Id)).ToList();
        if (choices.Count == 0)
        {
            await Shell.Current.DisplayAlertAsync(null,
                _allTags.Count == 0 ? AppResources.Find_NoTagsYet : AppResources.Find_EveryTagIsAFilter, AppResources.Common_OK);
            return;
        }

        // The sheet answers with the text of the button tapped, Cancel's included, so a tag
        // of that name is listed as "tag: Cancel" to tell the two apart.
        var cancel = AppResources.Common_Cancel;
        var labels = choices.Select(t => t.Name == cancel ? Loc.Format(AppResources.Find_TagFilter, t.Name) : t.Name).ToArray();

        var chosen = await Shell.Current.DisplayActionSheetAsync(AppResources.Find_SearchByTag, cancel, null, labels);
        var index = Array.IndexOf(labels, chosen);
        if (index >= 0)
            await AddTagFilterAsync(choices[index]);
    }

    [RelayCommand]
    private void ClearText() => Text = string.Empty;

    [RelayCommand]
    private async Task RemovePlaceFilterAsync()
    {
        PlaceFilter = null;
        await SearchAsync();
    }

    // "in: a location": the same picker as Move, with nothing to choose but locations.
    [RelayCommand]
    private async Task PickPlaceFilterAsync()
    {
        var pick = await _placePicker.PickAsync(new PlacePickRequest(
            AppResources.Find_SearchInTitle, null, PlaceFilter?.Id, AppResources.Place_SearchIn, AllowNone: false));

        if (pick?.LocationId is not int id)
            return;

        // The picker may offer a location added since this page loaded its list.
        if (!_locationsById.ContainsKey(id))
            _locationsById = (await _locationRepository.GetAllAsync()).ToDictionary(l => l.Id);

        PlaceFilter = _locationsById.GetValueOrDefault(id);
        await SearchAsync();
    }

    [RelayCommand]
    private void ShowItems() => ShowingItems = true;

    [RelayCommand]
    private void ShowPlaces() => ShowingItems = false;

    // --- Opening results, and remembering the search that found them --------

    [RelayCommand]
    private async Task OpenItemAsync(FindItemRow row)
    {
        Remember();
        await Shell.Current.GoToAsync($"itemdetail?itemId={row.Item.Id}");
    }

    [RelayCommand]
    private async Task OpenPlaceAsync(FindPlaceRow row)
    {
        Remember();
        await Shell.Current.GoToAsync(Routes.Place(row.Location.Id));
    }

    // The swipe on a location in the results, as on the Locations tab.
    [RelayCommand]
    private async Task DeletePlaceAsync(FindPlaceRow row)
    {
        if (await _deletion.ConfirmAndDeleteAsync(row.Location.Id, row.Location.Name))
            await ReloadAsync();
    }

    [RelayCommand]
    private Task NewItemAsync() =>
        Shell.Current.GoToAsync(Routes.Snap(PlaceFilter?.Id));

    [RelayCommand]
    private async Task RunRecentAsync(RecentSearch recent)
    {
        PlaceFilter = recent.PlaceId is int id ? _locationsById.GetValueOrDefault(id) : null;
        TagFilters.Clear();
        foreach (var tag in _allTags.Where(t => recent.TagIds.Contains(t.Id)))
            TagFilters.Add(tag);

        // Set without the debounce, which would only run the same search again.
        SetTextQuietly(recent.Text);
        await SearchAsync();
    }

    [RelayCommand]
    private void ClearRecent()
    {
        Recent = [];
        WriteRecent([]);
    }

    [RelayCommand]
    private Task BackAsync() => Shell.Current.GoToAsync("..");

    // Only a search that found what the user opened is worth offering again.
    private void Remember()
    {
        if (_shownSearch is not { } search)
            return;

        var list = ReadRecent()
            .Where(r => r.Label != search.Label)
            .Prepend(search)
            .Take(MaxRecent)
            .ToList();

        WriteRecent(list);
        Recent = RecentRows(list);
    }

    private ObservableCollection<RecentRow> RecentRows(IEnumerable<RecentSearch> searches) =>
        new(searches.Select((search, i) => new RecentRow(search, ChipsOf(search), IsFirst: i == 0)));

    private IReadOnlyList<RecentChip> ChipsOf(RecentSearch search)
    {
        var chips = new List<RecentChip>();
        if (search.PlaceName is not null)
            chips.Add(new RecentChip(Loc.Format(AppResources.Find_InFilter, search.PlaceName), null));
        for (var i = 0; i < search.TagIds.Length && i < search.TagNames.Length; i++)
        {
            var color = _allTags.FirstOrDefault(t => t.Id == search.TagIds[i])?.Color ?? TagPalette.Colors[^1];
            chips.Add(new RecentChip(Loc.Format(AppResources.Find_TagFilter, search.TagNames[i]), color));
        }

        return chips;
    }

    // A recent search whose place or tag has been deleted would quietly run as a
    // different search under a label that still names it; it is dropped instead. One
    // whose place or tags were renamed is relabelled.
    private List<RecentSearch> PrunedRecent()
    {
        var kept = new List<RecentSearch>();
        foreach (var recent in ReadRecent())
        {
            var place = recent.PlaceId is int id ? _locationsById.GetValueOrDefault(id) : null;
            var tags = _allTags.Where(t => recent.TagIds.Contains(t.Id)).ToList();
            if ((recent.PlaceId is not null && place is null) || tags.Count != recent.TagIds.Distinct().Count())
                continue;

            kept.Add(recent with { PlaceName = place?.Name, TagNames = tags.Select(t => t.Name).ToArray() });
        }

        WriteRecent(kept);
        return kept;
    }

    // On the device only, like everything else in the app. A value that no longer reads
    // (an older format) is treated as no history rather than an error.
    private static List<RecentSearch> ReadRecent()
    {
        try
        {
            var json = Preferences.Default.Get(RecentKey, string.Empty);
            return json.Length == 0 ? [] : JsonSerializer.Deserialize<List<RecentSearch>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void WriteRecent(List<RecentSearch> list) =>
        Preferences.Default.Set(RecentKey, JsonSerializer.Serialize(list));

    private static Task ShowFailureAsync(Exception ex) =>
        Shell.Current.DisplayAlertAsync(AppResources.Find_CouldNotSearch, $"{AppResources.Error_TryAgainInAMoment}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
}
