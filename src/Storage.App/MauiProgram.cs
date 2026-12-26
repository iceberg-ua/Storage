using CommunityToolkit.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storage.App.Services;
using Storage.Core.Data;
using Storage.Core.Repositories;
using Storage.Core.Services;

namespace Storage.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkitCamera()
			.ConfigureFonts(fonts =>
			{
				// One alias per weight. A custom font with FontAttributes="Bold" is only
				// faked by thickening the regular cut, so styles pick the weight by family.
				fonts.AddFont("PlusJakartaSans-Regular.ttf", "JakartaRegular");
				fonts.AddFont("PlusJakartaSans-SemiBold.ttf", "JakartaSemiBold");
				fonts.AddFont("PlusJakartaSans-Bold.ttf", "JakartaBold");
				fonts.AddFont("PlusJakartaSans-ExtraBold.ttf", "JakartaExtraBold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif
		// The only trace a Release build leaves of a failure. The app's own messages and
		// everyone's warnings; EF Core would otherwise log every query.
		builder.Logging.AddProvider(new FileLogProvider(Path.Combine(LogDirectory(), "komora.log")));
		builder.Logging.AddFilter<FileLogProvider>(null, LogLevel.Warning);
		builder.Logging.AddFilter<FileLogProvider>("Storage", LogLevel.Information);

#if ANDROID
		// Every text field sits in a FieldSurface box, which is its outline. Android draws
		// an underline of its own under an EditText; a transparent tint takes it away
		// without dropping the padding the native background gives.
		var noTint = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
		Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
			handler.PlatformView.BackgroundTintList = noTint);
		Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
			handler.PlatformView.BackgroundTintList = noTint);

		// A TextView adds room above and below each line for the font's tallest marks.
		// Plus Jakarta Sans reaches far, so every label stood a few dp taller than the
		// same text in the mockups, where CSS sets a line by its ascent and descent; down
		// a page the gaps added up. Without it, lines sit as the mockups draw them.
		Microsoft.Maui.Handlers.LabelHandler.Mapper.AppendToMapping("NoFontPadding", (handler, _) =>
			handler.PlatformView.SetIncludeFontPadding(false));
		// The same for a Button's text, which otherwise sat about 2 dp below the middle:
		// the padding the font asks for is taller above the text than below it.
		Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("NoFontPadding", (handler, _) =>
			handler.PlatformView.SetIncludeFontPadding(false));

		// Jakarta has no Cyrillic; each weight falls back to the same weight of Manrope
		// instead of Android's regular-only system font. Registered after ConfigureFonts,
		// so this replaces MAUI's manager and wraps it.
		builder.Services.AddSingleton<IFontManager>(services =>
			new Platforms.Android.CyrillicFallbackFontManager(
				new FontManager(services.GetRequiredService<IFontRegistrar>(), services)));
#elif IOS || MACCATALYST
		// The same on iOS, where an Entry draws a rounded border of its own instead.
		Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
			handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None);
#endif

		// Configure SQLite database
		var dbPath = Path.Combine(FileSystem.AppDataDirectory, "storage.db");
		// A factory, not one shared context: each repository call takes a context of its
		// own, so pages loading at the same time don't collide on it.
		builder.Services.AddSingleton<DataChanges>();
		builder.Services.AddSingleton<DatabaseStartup>();
		builder.Services.AddDbContextFactory<StorageDbContext>((services, options) =>
			options
				// One query unless it asks for AsSplitQuery. That is EF's default, but left
				// unsaid EF warns about it, which would fill the log file with noise.
				.UseSqlite($"Data Source={dbPath}", sqlite =>
					sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery))
				.AddInterceptors(
					// Gives every connection the unicode_lower function that search relies
					// on to ignore case outside the ASCII range.
					new UnicodeLowerInterceptor(),
					// Counts every write, so the tabs reload only when something changed.
					new DataChangeInterceptor(services.GetRequiredService<DataChanges>())));

		// Register repositories — stateless now that each call opens its own context
		builder.Services.AddSingleton<IItemRepository, ItemRepository>();
		builder.Services.AddSingleton<ILocationRepository, LocationRepository>();
		builder.Services.AddSingleton<ITagRepository, TagRepository>();

		// Register services
		builder.Services.AddSingleton<IImageCompressor, MauiImageCompressor>();
		builder.Services.AddSingleton<IGalleryPicker, MauiGalleryPicker>();
		builder.Services.AddTransient<LocationDeletion>();
		builder.Services.AddTransient<TagDeletion>();
		// One picker request at a time, shared by whoever opens it and the page itself.
		builder.Services.AddSingleton<PlacePicker>();
		builder.Services.AddSingleton<IPhotoService>(sp => new PhotoService(
			FileSystem.AppDataDirectory,
			sp.GetRequiredService<IImageCompressor>(),
			sp.GetRequiredService<IGalleryPicker>(),
			sp.GetRequiredService<ILogger<PhotoService>>()));

		// Register ViewModels
		builder.Services.AddTransient<ViewModels.FindViewModel>();
		builder.Services.AddTransient<ViewModels.AddItemViewModel>();
		builder.Services.AddTransient<ViewModels.ItemDetailViewModel>();
		builder.Services.AddTransient<ViewModels.LocationsViewModel>();
		builder.Services.AddTransient<ViewModels.AddLocationViewModel>();
		builder.Services.AddTransient<ViewModels.TagsViewModel>();
		builder.Services.AddTransient<ViewModels.EditTagViewModel>();
		builder.Services.AddTransient<ViewModels.CreateViewModel>();
		builder.Services.AddTransient<ViewModels.PlaceViewModel>();
		builder.Services.AddTransient<ViewModels.HomeViewModel>();
		builder.Services.AddTransient<ViewModels.PickPlaceViewModel>();

		// Register Pages
		builder.Services.AddTransient<Views.FindPage>();
		builder.Services.AddTransient<Views.AddItemPage>();
		builder.Services.AddTransient<Views.ItemDetailPage>();
		builder.Services.AddTransient<Views.LocationsPage>();
		builder.Services.AddTransient<Views.AddLocationPage>();
		builder.Services.AddTransient<Views.TagsPage>();
		builder.Services.AddTransient<Views.EditTagPage>();
		builder.Services.AddTransient<Views.CameraPage>();
		builder.Services.AddTransient<Views.CreatePage>();
		builder.Services.AddTransient<Views.PlacePage>();
		builder.Services.AddTransient<Views.HomePage>();
		builder.Services.AddTransient<Views.PickPlacePage>();

		var app = builder.Build();

		CrashLog.Watch(app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Storage.App"));

		// Apply any pending migrations (creates the SQLite DB on first run). When that fails,
		// App shows an error page in place of the tabs.
		app.Services.GetRequiredService<DatabaseStartup>().TryMigrate();

		return app;
	}

	// On Android, the app's folder on shared storage: a Release build's private folder
	// cannot be read with adb, and this one can (see README, "The log file"). Needs no
	// permission; null while that storage is not mounted.
	private static string LogDirectory()
	{
#if ANDROID
		if (Android.App.Application.Context.GetExternalFilesDir(null)?.AbsolutePath is { } shared)
			return Path.Combine(shared, "logs");
#endif
		return Path.Combine(FileSystem.AppDataDirectory, "logs");
	}
}
