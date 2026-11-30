using System.ComponentModel;

namespace Storage.App.Services;

/// <summary>
/// How much of the screen the system bars take (the status bar at the top, the gesture or
/// button bar at the bottom, a camera cutout), as padding for a page drawn edge to edge.
/// </summary>
/// <remarks>
/// MAUI pads each page by these itself, but only once Android hands that page its insets,
/// which for a page Shell has just switched to comes a frame after it is first drawn: the
/// tab pages appeared under the status bar and then dropped into place (VOL-84). The bars
/// do not change between pages, so they are kept here as the window reports them, and a
/// tab page binds its padding to this instead (with <c>SafeAreaEdges="None"</c>). The
/// padding is then right from the page's first frame.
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
    /// Pads <paramref name="page"/> by the system bars from here, and stops MAUI padding
    /// anything on it. Call from the page's constructor.
    /// </summary>
    /// <remarks>
    /// On Android a ContentPage does not pad itself; MAUI pads whichever layout or
    /// ScrollView inside it sits under a bar, judged by where that view is on screen. That
    /// is known only after a layout pass, so the padding came a frame late, and a view not
    /// laid out yet is padded as if it were at the top. So every layout and ScrollView on
    /// the page is set to <c>SafeAreaEdges.None</c> by implicit styles, and only the page's
    /// own padding keeps content clear of the bars.
    /// </remarks>
    public static void PadPage(ContentPage page)
    {
        page.SafeAreaEdges = SafeAreaEdges.None;
        page.SetBinding(Page.PaddingProperty, new Binding(nameof(Padding), source: Current));

        page.Resources.Add(EdgeToEdge(typeof(Layout), derived: true));
        page.Resources.Add(EdgeToEdge(typeof(ScrollView), derived: true));
    }

    private static Style EdgeToEdge(Type type, bool derived) => new(type)
    {
        ApplyToDerivedTypes = derived,
        Setters = { new Setter { Property = GetSafeAreaEdgesProperty(type), Value = SafeAreaEdges.None } }
    };

    private static BindableProperty GetSafeAreaEdgesProperty(Type type) =>
        type == typeof(ScrollView) ? ScrollView.SafeAreaEdgesProperty : Layout.SafeAreaEdgesProperty;
}
