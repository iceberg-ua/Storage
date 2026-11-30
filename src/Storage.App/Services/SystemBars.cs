using System.ComponentModel;

namespace Storage.App.Services;

/// <summary>
/// How much of the screen the system bars take (the status bar at the top, the gesture or
/// button bar at the bottom, a camera cutout), as padding for a page drawn edge to edge.
/// Android only: MainActivity keeps it up to date.
/// </summary>
/// <remarks>
/// On Android MAUI does not pad a ContentPage itself. It pads whichever layout or ScrollView
/// on the page sits under a bar, judged by that view's position on screen, which it knows
/// only after a layout pass; a view not laid out yet is padded as if it were at the top.
/// So a tab page Shell had just switched to was drawn under the status bar and dropped
/// into place a frame later (VOL-84). The bars do not change between pages, so they are
/// kept here, and the tab pages pad themselves by them (<see cref="PadPage"/>).
/// </remarks>
public sealed class SystemBars : INotifyPropertyChanged
{
    public static SystemBars Current { get; } = new();

    private Thickness _padding;

    private SystemBars()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The bars' sizes in device-independent units; zero until the window reports them.</summary>
    public Thickness Padding
    {
        get => _padding;
        private set
        {
            if (_padding == value)
                return;
            _padding = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Padding)));
        }
    }

    /// <summary>Called by the platform when the window's insets change.</summary>
    public void Update(Thickness padding) => Padding = padding;

    /// <summary>
    /// On Android, pads <paramref name="page"/> by the system bars from here and stops MAUI
    /// padding anything on it, so the padding is right from the page's first frame. Call
    /// from the page's constructor. Elsewhere MAUI's own safe area is left as it was.
    /// </summary>
    /// <remarks>
    /// Implicit styles set every layout and ScrollView on the page to
    /// <c>SafeAreaEdges.None</c>, so only the page's own padding keeps content clear of the
    /// bars. They stop applying, and that view is padded by MAUI again (a frame late, or as
    /// if at the top), if the view is given an explicit <c>Style</c>, or if an implicit style
    /// for a concrete layout type (say <c>Grid</c>) is added to the app's resources, which
    /// would win over these. A page-level implicit Layout or ScrollView style in XAML would
    /// make the <c>Add</c> calls below throw.
    /// </remarks>
    public static void PadPage(ContentPage page)
    {
        if (!OperatingSystem.IsAndroid())
            return;

        page.SafeAreaEdges = SafeAreaEdges.None;
        page.SetBinding(Page.PaddingProperty, new Binding(nameof(Padding), source: Current));

        page.Resources.Add(EdgeToEdge(typeof(Layout)));
        page.Resources.Add(EdgeToEdge(typeof(ScrollView)));
    }

    // Every safe-area-aware type shares one SafeAreaEdges property, so Layout's serves both.
    private static Style EdgeToEdge(Type type) => new(type)
    {
        ApplyToDerivedTypes = true,
        Setters = { new Setter { Property = Layout.SafeAreaEdgesProperty, Value = SafeAreaEdges.None } }
    };
}
