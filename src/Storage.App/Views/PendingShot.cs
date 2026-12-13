namespace Storage.App.Views;

/// <summary>A Snap shot between the camera and its saved file.</summary>
/// <param name="order">When it was taken among the page's shots, from 0.</param>
internal sealed class PendingShot(int order)
{
    public int Order { get; } = order;

    /// <summary>A small copy of the capture for the strip; null until it is made.</summary>
    public ImageSource? Preview { get; set; }
}
