using Storage.App.Views;

namespace Storage.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();

		// Register routes for navigation.
		// Everything new is made on "create", pushed with a "kind" and an optional
		// "locationId". The two below are the edit forms, pushed with the id to edit.
		Routing.RegisterRoute("create", typeof(CreatePage));
		Routing.RegisterRoute("edititem", typeof(AddItemPage));
		Routing.RegisterRoute("editlocation", typeof(AddLocationPage));

		// Pushed with a "locationId": one location's page. Opening a location inside it
		// pushes another, so Back walks up the tree one level at a time.
		Routing.RegisterRoute("place", typeof(PlacePage));

		// Pushed with an "itemId". Tapping an item in a list opens this read-only view;
		// the edit form is reached from here, so "edititem" is never the tap target.
		Routing.RegisterRoute("itemdetail", typeof(ItemDetailPage));

		// Pushed with an optional "tagId" to edit an existing tag instead of adding one.
		Routing.RegisterRoute("edittag", typeof(EditTagPage));

		// The Find page pushed over a location's page or the Locations tab, with the place
		// or the Places tab already chosen; the Find tab is the same page at the root.
		Routing.RegisterRoute("search", typeof(FindPage));

		// Modal. Opened through PlacePicker, which hands the choice back to its caller.
		Routing.RegisterRoute("pickplace", typeof(PickPlacePage));

		// The same camera page, opened first for a new item: "snap", with an optional
		// "locationId". It replaces itself with the create page once the photos are taken.
		Routing.RegisterRoute("snap", typeof(CameraPage));

		// Pops back with a "photoFileName" for the item form to pick up, on the item
		// edit page or the create page.
		Routing.RegisterRoute("camera", typeof(CameraPage));
	}

	protected override void OnNavigating(ShellNavigatingEventArgs args)
	{
		base.OnNavigating(args);
#if ANDROID
		if (!args.Cancelled)
			JumpToTab(args.Target.Location);
#endif
	}

#if ANDROID
	// MAUI 11 on Android keeps the tabs of the TabBar in a ViewPager2 and always animates
	// a tab change, so Home to Find visibly scrolled past Locations and Tags. It only
	// animates when the pager is not on the tab already, so this moves the pager there
	// first, without animation, just before Shell switches. Relies on MAUI internals
	// (ShellItemHandler.SwitchToSection): check it still works after a MAUI update.
	private void JumpToTab(Uri target)
	{
		var location = target.OriginalString;
		if (!location.StartsWith("//", StringComparison.Ordinal) || CurrentItem is not { } item)
			return;

		var route = location[2..].Split('/', '?')[0];
		var index = item.Items.ToList().FindIndex(section =>
			section.Route == route || section.Items.Any(content => content.Route == route));

		if (index >= 0 && Platform.CurrentActivity?.Window?.DecorView is { } root
			&& FindTabPager(root, item.Items.Count) is { } pager && pager.CurrentItem != index)
			pager.SetCurrentItem(index, false);
	}

	// The pager with one page per tab. Each tab holds a pager of its own, with one page
	// per ShellContent, and there is an empty one above them, so the count tells it apart.
	private static AndroidX.ViewPager2.Widget.ViewPager2? FindTabPager(Android.Views.View view, int tabs)
	{
		if (view is AndroidX.ViewPager2.Widget.ViewPager2 pager && pager.Adapter?.ItemCount == tabs)
			return pager;

		if (view is Android.Views.ViewGroup group)
			for (var i = 0; i < group.ChildCount; i++)
				if (group.GetChildAt(i) is { } child && FindTabPager(child, tabs) is { } found)
					return found;

		return null;
	}
#endif
}
