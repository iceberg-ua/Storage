using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Core;
using Storage.App.Services;
using Storage.App.ViewModels;
using Storage.Core.Repositories;
using Storage.Core.Services;
using Storage.App.Resources.Strings;

namespace Storage.App.Views;

// Deliberately code-behind rather than MVVM: nearly everything here is direct
// manipulation of the CameraView control and page lifecycle, which a ViewModel
// would only have to reach back into the view to do.
//
// The page itself is transient (see MauiProgram) and Shell's route factory builds a
// fresh one per navigation, so no state here outlives a visit. The camera *device*
// does — it is a single-owner OS resource — which is why every start and stop below
// goes through one gate and why teardown finishes before the handler is dropped.
//
// Two ways in. "camera": one photo for a form that is already open, reviewed, then
// handed back. "snap": the start of a new item — photos one after another, each kept as
// it is taken, a place chosen up top, then Next swaps this page for the item form with
// both filled in.
public partial class CameraPage : ContentPage, IQueryAttributable
{
    /// <summary>Ceiling on the wait for the CameraView's handler. A layout pass takes
    /// milliseconds; this only exists so a page that will never lay out shows a message
    /// instead of hanging on a black screen.</summary>
    private static readonly TimeSpan HandlerWaitTimeout = TimeSpan.FromSeconds(5);

    private readonly IPhotoService _photoService;
    private readonly IImageCompressor _compressor;
    private readonly ILocationRepository _locationRepository;
    private readonly PlacePicker _placePicker;

    // Snap mode: the photos taken so far, in order, and where the item will go. The
    // files are written as they are taken; until Next hands them to the form, closing
    // the camera is what deletes them.
    private readonly List<string> _snapPhotos = [];
    private bool _isSnap;
    private bool _isOpened;
    private int? _snapLocationId;
    private bool _isPicking;

    // The strip, rebuilt from _snapPhotos and _pendingShots so each thumbnail can say
    // which one it is.
    private readonly ObservableCollection<SnapThumb> _strip = [];

    // Shots the camera has returned but that are still being compressed and written:
    // shown in the strip from a small preview of the capture, so the strip answers the
    // shutter at once instead of after the save (measured at 250–450 ms on a Pixel 8).
    private readonly List<PendingShot> _pendingShots = [];

    // Where each saved photo stands in the strip: a shot's number from when it was taken,
    // a gallery pick's from when it was saved. Saves can finish out of order, so the strip
    // and the photos handed to the form go by this, and the main photo never moves.
    private readonly Dictionary<string, int> _shotOrder = [];
    private int _shotsTaken;

    // A shot's preview, kept under its saved file for as long as the photo is in the strip.
    // Every rebuild makes new Image controls, so the file's thumbnail loads again each
    // time; the preview underneath keeps the slot from going blank while it does.
    private readonly Dictionary<string, ImageSource> _handoverPreviews = [];

    // Longest edge of a strip preview: the 52-unit slot at about 3 pixels a unit. The raw
    // capture would decode whole, 48 MB a shot on a Pixel 8, every time the strip rebuilds.
    private const int PreviewEdgePixels = 160;

    // Photos still being written (a shot or a gallery pick being compressed). Next and
    // Cancel wait for them, so none lands after the page has handed its photos over or
    // thrown them away, and the limit counts them, so quick taps cannot pass it.
    private readonly List<Task> _pendingSaves = [];
    private int _savesInFlight;

    // Set by Cancel's "Discard": a save that finishes after it deletes its file.
    private bool _isDiscarding;

    // The system gallery picker covers the page; coming back from it is not a reason to
    // run the permission check and start the camera again.
    private bool _isPickingFromGallery;

    // Every transition that binds or unbinds the camera takes this first. Without it
    // OnAppearing and Window.Resumed — which both fire when Android brings the app
    // back — can each see _previewRunning still false and bind the camera twice.
    private readonly SemaphoreSlim _cameraGate = new(1, 1);

    // Raw capture bytes, held only between the shutter and Retake/Use photo.
    private byte[]? _pendingCapture;

    // Set while "Use photo" writes that capture to a file.
    private bool _isUsingPhoto;

    private Window? _window;
    private bool _previewRunning;

    // Set while the preview starts, and what the camera reported meanwhile: the toolkit
    // raises most failed starts as ErrorOccurred and returns as if they had worked.
    private bool _isStarting;
    private Exception? _startError;

    // The message on show is about the camera permission, so it is out of date once that
    // has been granted.
    private bool _needsPermission;
    private bool _isClosing;

    public CameraPage(IPhotoService photoService, IImageCompressor compressor, ILocationRepository locationRepository, PlacePicker placePicker)
    {
        InitializeComponent();

        _photoService = photoService;
        _compressor = compressor;
        _locationRepository = locationRepository;
        _placePicker = placePicker;
        BindableLayout.SetItemsSource(SnapStrip, _strip);
        Camera.MediaCaptured += OnMediaCaptured;
        Camera.MediaCaptureFailed += OnMediaCaptureFailed;
        Camera.ErrorOccurred += OnCameraError;
    }

    // "snap" turns on the new-item flow; "locationId" is where the item starts out. Only
    // on the way in: Shell can send the route's query again when a page on top (the place
    // picker) pops, and the place picked there must not be reset to the original one.
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_isOpened)
            return;

        _isOpened = true;
        if (query.ContainsKey("snap"))
        {
            _isSnap = true;
            if (query.TryGetValue("locationId", out var id) && int.TryParse(Convert.ToString(id), out var locationId))
                _snapLocationId = locationId;

            SingleBar.IsVisible = false;
            SnapTopBar.IsVisible = true;
            SnapBottomBar.IsVisible = true;
            UpdateSnapCount();
            _ = ShowPlaceAsync();
        }

        query.Clear();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // A camera held by a backgrounded app will not reopen, so track the window
        // and release the preview whenever the app stops.
        AttachWindow();

        // A capture waiting on Retake/Use photo must survive the page coming back.
        if (ReviewLayer.IsVisible || _isPickingFromGallery)
            return;

        await StartAsync();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();

        DetachWindow();

        await StopPreviewAsync();

        if (!_isClosing)
            return;

        // On the way out for good. Drop the subscriptions before the native view goes,
        // so a capture callback already in flight cannot land on a dead handler.
        Camera.MediaCaptured -= OnMediaCaptured;
        Camera.MediaCaptureFailed -= OnMediaCaptureFailed;
        Camera.ErrorOccurred -= OnCameraError;

        // StopCameraPreview only *starts* the unbind; it finishes on the platform's own
        // camera thread. Disconnecting the handler in the same breath disposes the native
        // view mid-unbind and leaves the device half-released — which the next visit to
        // this page pays for, not this one. Yield to the dispatcher so the queued native
        // teardown drains first.
        await Dispatcher.DispatchAsync(() => { });

        try
        {
            Camera.Handler?.DisconnectHandler();
        }
        catch (Exception)
        {
            // The handler may already be gone; there is nothing left to release.
        }
    }

    private void AttachWindow()
    {
        // OnAppearing can run more than once per visit (returning from the gallery
        // picker, for one), and double subscription means double release.
        if (_window is not null)
            return;

        _window = Application.Current?.Windows.FirstOrDefault();
        if (_window is null)
            return;

        _window.Stopped += OnWindowStopped;
        _window.Resumed += OnWindowResumed;
    }

    private void DetachWindow()
    {
        if (_window is null)
            return;

        _window.Stopped -= OnWindowStopped;
        _window.Resumed -= OnWindowResumed;
        _window = null;
    }

    // MediaPicker's permission handling came for free; CameraView's does not.
    private async Task StartAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
            status = await Permissions.RequestAsync<Permissions.Camera>();

        if (status != PermissionStatus.Granted)
        {
            // Android stops showing the rationale once the user has picked
            // "don't ask again" — at that point only app settings can undo it.
            if (Permissions.ShouldShowRationale<Permissions.Camera>())
            {
                ShowMessage(AppResources.Camera_NeedsAccess, offerGallery: true, needsPermission: true);
            }
            else
            {
                ShowMessage(
                    AppResources.Camera_AccessOff,
                    offerGallery: true,
                    offerSettings: true,
                    needsPermission: true);
            }

            return;
        }

        IReadOnlyList<CameraInfo> cameras;
        try
        {
            cameras = await Camera.GetAvailableCameras(CancellationToken.None);
        }
        catch (Exception ex)
        {
            ShowCouldNotOpen(ex);
            return;
        }

        if (cameras.Count == 0)
        {
            ShowMessage(AppResources.Camera_NoCamera, offerGallery: true);
            return;
        }

        // Rear is the better lens for photographing a shelf; fall back to whatever exists.
        Camera.SelectedCamera = cameras.FirstOrDefault(c => c.Position == CameraPosition.Rear) ?? cameras[0];

        await ShowLiveAsync();
    }

    private async Task ShowLiveAsync()
    {
        MessageLayer.IsVisible = false;
        ReviewLayer.IsVisible = false;
        LiveLayer.IsVisible = true;

        await StartPreviewAsync();
    }

    private async Task StartPreviewAsync()
    {
        await _cameraGate.WaitAsync();
        try
        {
            // Re-checked inside the gate: a caller that queued behind a start, or behind
            // the teardown, must not bind a second session or revive a closing page.
            if (_previewRunning || _isClosing)
                return;

            // Before the handler is there: connecting it can already report a failure.
            _startError = null;
            _isStarting = true;

            if (!await WaitForHandlerAsync())
            {
                ShowMessage(
                    AppResources.Camera_DidNotStart,
                    offerGallery: true,
                    offerRetry: true);
                return;
            }

            await Camera.StartCameraPreview(CancellationToken.None);

            if (_startError is { } error)
            {
                // Nothing may stay bound behind the message.
                Camera.StopCameraPreview();
                ShowCouldNotOpen(error);
                return;
            }

            _previewRunning = true;
        }
        catch (Exception ex)
        {
            // A camera the previous owner has not finished releasing lands here. Say so
            // rather than letting it surface as an unhandled native crash.
            ShowCouldNotOpen(ex);
        }
        finally
        {
            _isStarting = false;
            _cameraGate.Release();
        }
    }

    private void ShowCouldNotOpen(Exception ex) =>
        ShowMessage($"{AppResources.Camera_CouldNotOpen}\n\n{ex.Message}", offerGallery: true, offerRetry: true);

    private void OnCameraError(object? sender, ErrorOccurredEventArgs e)
    {
        if (_isClosing)
            return;

        // The start shows it itself once it returns.
        if (_isStarting)
        {
            _startError = e.Exception;
            return;
        }

        // Only over the live preview: a review, or a message already on show (the one about
        // the permission, say), stays. _previewRunning is left alone, so that Try again
        // stops whatever is still bound before it starts over.
        Dispatcher.Dispatch(() =>
        {
            if (!_isClosing && LiveLayer.IsVisible)
                ShowCouldNotOpen(e.Exception);
        });
    }

    // The CameraView lives inside LiveLayer, which starts collapsed, so its handler is
    // only built once a layout pass has run with the layer visible. Setting IsVisible
    // merely queues that pass — it has not happened by the time we get here, and the
    // toolkit throws "Unable to retrieve Handler" if we start the preview first.
    //
    // Only the first visit of a session is slow enough to hide this: the permission
    // prompt and the initial, uncached GetAvailableCameras give the layout pass room to
    // land. Once both are warm the second visit outruns it, which is exactly why the
    // failure showed up on the second item and never the first.
    private async Task<bool> WaitForHandlerAsync()
    {
        if (Camera.Handler is not null)
            return true;

        var handlerReady = new TaskCompletionSource();

        void OnHandlerChanged(object? sender, EventArgs e)
        {
            if (Camera.Handler is not null)
                handlerReady.TrySetResult();
        }

        Camera.HandlerChanged += OnHandlerChanged;
        try
        {
            // The handler can land between the check above and the subscription.
            if (Camera.Handler is not null)
                return true;

            var winner = await Task.WhenAny(handlerReady.Task, Task.Delay(HandlerWaitTimeout));
            return winner == handlerReady.Task && Camera.Handler is not null;
        }
        finally
        {
            Camera.HandlerChanged -= OnHandlerChanged;
        }
    }

    private async Task StopPreviewAsync()
    {
        await _cameraGate.WaitAsync();
        try
        {
            if (!_previewRunning)
                return;

            // Cleared before the call, not after: if the stop throws, the session is gone
            // either way and a later start must be allowed to rebind.
            _previewRunning = false;
            Camera.StopCameraPreview();
        }
        catch (Exception)
        {
            // Teardown races with the handler being disconnected; nothing to recover.
        }
        finally
        {
            _cameraGate.Release();
        }
    }

    private void ShowMessage(
        string message,
        bool offerGallery = false,
        bool offerSettings = false,
        bool offerRetry = false,
        bool needsPermission = false)
    {
        _needsPermission = needsPermission;
        RetryButton.IsVisible = offerRetry;
        MessageLabel.Text = message;
        GalleryFallbackButton.IsVisible = offerGallery;
        SettingsButton.IsVisible = offerSettings;
        ContinueButton.IsVisible = _isSnap;

        LiveLayer.IsVisible = false;
        ReviewLayer.IsVisible = false;
        MessageLayer.IsVisible = true;
    }

    private async void OnShutterTapped(object? sender, TappedEventArgs e)
    {
        // A tap that lands while the page is closing, or after backgrounding released
        // the preview, would capture against a camera that is no longer bound.
        if (_isClosing || !_previewRunning || Camera.IsBusy)
            return;

        if (_isSnap && IsSnapFull)
        {
            await DisplayAlertAsync(AppResources.Photos_MostForOneItem, Loc.Format(AppResources.Photos_LimitTapNext, AddItemViewModel.MaxPhotosPerItem), AppResources.Common_OK);
            return;
        }

        // The capture itself takes 300–400 ms, so answer the tap now rather than leave the
        // screen still until the photo comes back.
        PlayShutterFeedback((VisualElement)sender!);

        try
        {
            await Camera.CaptureImage(CancellationToken.None);
        }
        catch (Exception ex)
        {
            ShowMessage($"{AppResources.Camera_CouldNotTake}\n\n{ex.Message}", offerGallery: true, offerRetry: true);
        }
    }

    private void OnMediaCaptured(object? sender, MediaCapturedEventArgs e)
    {
        // Fires on the platform's camera thread, which can outrun a page already on its
        // way out. Nothing below should touch views that are about to be torn down.
        if (_isClosing)
            return;

        // The event stream is only valid inside the handler, so copy it out.
        using var buffer = new MemoryStream();
        e.Media.CopyTo(buffer);
        _pendingCapture = buffer.ToArray();

        // Handler runs off the UI thread on Android. In Snap there is no review: the
        // photo is kept at once and the camera stays live for the next one.
        if (_isSnap)
        {
            var bytes = _pendingCapture;
            _pendingCapture = null;

            // Counted at once, on this thread, so a second tap right after sees it.
            Interlocked.Increment(ref _savesInFlight);
            Dispatcher.Dispatch(() => Track(KeepSnapAsync(bytes)));
            return;
        }

        Dispatcher.Dispatch(ShowReview);
    }

    // A quick dim of the preview, like a shutter closing, and the button pressing in.
    private void PlayShutterFeedback(VisualElement shutter)
    {
        _ = DimAsync(ShutterFlash);
        _ = PressAsync(shutter);

        // A new fade replaces one still running and reports the old one as cancelled, so
        // only the fade that finishes hides the overlay; quick taps each get their own.
        static async Task DimAsync(VisualElement flash)
        {
            flash.Opacity = 0.6;
            flash.IsVisible = true;
            if (!await flash.FadeToAsync(0, 220, Easing.CubicOut))
                flash.IsVisible = false;
        }

        static async Task PressAsync(VisualElement shutter)
        {
            await shutter.ScaleToAsync(0.9, 60, Easing.CubicOut);
            await shutter.ScaleToAsync(1, 140, Easing.CubicOut);
        }
    }

    private void OnMediaCaptureFailed(object? sender, MediaCaptureFailedEventArgs e)
    {
        if (_isClosing)
            return;

        Dispatcher.Dispatch(() =>
            ShowMessage($"{AppResources.Camera_CouldNotTake}\n\n{e.FailureReason}", offerGallery: true, offerRetry: true));
    }

    private void ShowReview()
    {
        var bytes = _pendingCapture;
        if (bytes is null || _isClosing)
            return;

        ReviewImage.Source = ImageSource.FromStream(() => new MemoryStream(bytes));

        LiveLayer.IsVisible = false;
        MessageLayer.IsVisible = false;
        ReviewLayer.IsVisible = true;
    }

    private async void OnRetakeClicked(object? sender, EventArgs e)
    {
        if (_isUsingPhoto)
            return;

        _pendingCapture = null;
        ReviewImage.Source = null;
        await ShowLiveAsync();
    }

    private async void OnUsePhotoClicked(object? sender, EventArgs e)
    {
        // The button still answers while the first tap's photo is being written; a second
        // one would write it again, to a file nothing refers to.
        if (_isUsingPhoto || _pendingCapture is not byte[] bytes)
            return;

        _isUsingPhoto = true;
        SetBusy(true);
        try
        {
            using var stream = new MemoryStream(bytes);
            var fileName = await _photoService.SaveAsync(stream);
            await CloseAsync(fileName);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            await DisplayAlertAsync(AppResources.Camera_CouldNotSave, $"{AppResources.Camera_TryTakingAgain}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
        finally
        {
            _isUsingPhoto = false;
        }
    }

    private async void OnGalleryClicked(object? sender, EventArgs e)
    {
        if (_isSnap && IsSnapFull)
        {
            await DisplayAlertAsync(AppResources.Photos_MostForOneItem, Loc.Format(AppResources.Photos_Limit, AddItemViewModel.MaxPhotosPerItem), AppResources.Common_OK);
            return;
        }

        SetBusy(true);
        _isPickingFromGallery = true;
        if (_isSnap)
            Interlocked.Increment(ref _savesInFlight);

        var fromMessage = MessageLayer.IsVisible;
        var pick = PickFromGalleryAsync();
        if (_isSnap)
            Track(pick);

        // Picked from the message about the camera not opening: there is no strip on
        // show to add to, so carry on to the form with it. Out here, not in the pick,
        // because Next waits for every pending save, the pick among them.
        if (await pick && _isSnap && fromMessage)
            await NextAsync();
    }

    // True when a photo was picked.
    private async Task<bool> PickFromGalleryAsync()
    {
        try
        {
            // Writes the file too, compressing it on the way, so it is a pending save.
            var fileName = await _photoService.PickFromGalleryAsync();
            if (fileName is null)
                return false;

            if (!_isSnap)
            {
                await CloseAsync(fileName);
                return true;
            }

            await KeepAsync(fileName);
            return true;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(AppResources.Error_CouldNotImportPhoto, $"{AppResources.Error_TryDifferentImage}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
            return false;
        }
        finally
        {
            _isPickingFromGallery = false;
            SetBusy(false);

            // OnAppearing left the camera alone while the picker was up; it comes back on
            // here if it was showing. A no-op when it is already running or the page closing.
            if (LiveLayer.IsVisible)
                await StartPreviewAsync();
        }
    }

    // From the start: the camera may have failed with its preview still bound, or before
    // there was a camera to bind.
    private async void OnRetryClicked(object? sender, EventArgs e)
    {
        if (_isClosing || !MessageLayer.IsVisible)
            return;

        await StopPreviewAsync();
        await StartAsync();
    }

    private void OnSettingsClicked(object? sender, EventArgs e) => AppInfo.Current.ShowSettingsUI();

    private async void OnCancelClicked(object? sender, EventArgs e) => await CancelAsync();

    // Hardware back has to release the camera the same way the buttons do.
    protected override bool OnBackButtonPressed()
    {
        _ = CancelAsync();
        return true;
    }

    // Leaving Snap with photos taken throws them away, so it asks first.
    private async Task CancelAsync()
    {
        if (_isClosing)
            return;

        if (_isSnap)
        {
            // A shot still being written counts as taken.
            await WaitForSavesAsync();

            if (_snapPhotos.Count > 0)
            {
                if (!await DisplayAlertAsync(
                        AppResources.Camera_DiscardTitle, Loc.Count(AppResources.Camera_DiscardBody, _snapPhotos.Count),
                        AppResources.Camera_Discard, AppResources.Camera_KeepTaking))
                    return;
            }

            _isDiscarding = true;
            await _photoService.DeleteAllAsync(_snapPhotos.ToList());
            _snapPhotos.Clear();
            _handoverPreviews.Clear();
            _shotOrder.Clear();
            RefreshStrip();
        }

        await CloseAsync(null);
    }

    // --- Snap ----------------------------------------------------------------

    private bool IsSnapFull => _snapPhotos.Count + Volatile.Read(ref _savesInFlight) >= AddItemViewModel.MaxPhotosPerItem;

    // Keeps the save in the list Next and Cancel wait on, and takes it off the in-flight
    // count once it is done, however it ends. The count went up when the save started.
    private async void Track(Task save)
    {
        _pendingSaves.Add(save);
        try
        {
            await save;
        }
        catch (Exception)
        {
            // Reported by the save itself.
        }
        finally
        {
            _pendingSaves.Remove(save);
            Interlocked.Decrement(ref _savesInFlight);
            UpdateSnapCount();
        }
    }

    // Goes by the count, not the list: a shot is counted the moment it is taken but only
    // joins the list once the dispatcher gets to it.
    private async Task WaitForSavesAsync()
    {
        while (Volatile.Read(ref _savesInFlight) > 0)
        {
            var pending = _pendingSaves.ToList();
            await (pending.Count > 0 ? Task.WhenAll(pending) : Task.Delay(50));
        }
    }

    // The strip preview first, then the save: run side by side they share the CPU and
    // the preview loses most of its head start.
    private async Task KeepSnapAsync(byte[] bytes)
    {
        var shot = new PendingShot(_shotsTaken++);
        _pendingShots.Add(shot);

        try
        {
            shot.Preview = await MakePreviewAsync(bytes);
            RefreshStrip();

            using var saveSource = new MemoryStream(bytes);
            var fileName = await _photoService.SaveAsync(saveSource);
            _pendingShots.Remove(shot);
            await KeepAsync(fileName, shot.Preview, shot.Order);
        }
        catch (Exception ex)
        {
            _pendingShots.Remove(shot);
            RefreshStrip();
            await DisplayAlertAsync(AppResources.Camera_CouldNotSave, $"{AppResources.Camera_TryTakingAgain}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);
        }
    }

    // Null when it fails: the slot then stays empty until the saved thumbnail arrives.
    private async Task<ImageSource?> MakePreviewAsync(byte[] bytes)
    {
        try
        {
            // Off the UI thread: only the Android compressor moves its own work there, and
            // a full-size decode here would freeze the shutter animation just started.
            using var source = new MemoryStream(bytes);
            using var small = await Task.Run(() => _compressor.CompressAsync(source, PreviewEdgePixels, PhotoService.ThumbnailQuality));
            var preview = new byte[small.Length];
            small.ReadExactly(preview);
            return ImageSource.FromStream(() => new MemoryStream(preview));
        }
        catch (Exception)
        {
            return null;
        }
    }

    // A file written after Discard is nobody's, so it goes; otherwise it joins the strip,
    // including one that finishes while Next is waiting for it.
    // A shot goes in ahead of any photo taken after it; a gallery pick, which has no number
    // yet, gets the next one and goes at the end.
    private async Task KeepAsync(string fileName, ImageSource? preview = null, int? order = null)
    {
        if (_isDiscarding)
        {
            RefreshStrip();
            await _photoService.DeleteAsync(fileName);
            return;
        }

        var taken = order ?? _shotsTaken++;
        var index = _snapPhotos.FindIndex(f => OrderOf(f) > taken);
        _snapPhotos.Insert(index < 0 ? _snapPhotos.Count : index, fileName);
        _shotOrder[fileName] = taken;
        if (preview is not null)
            _handoverPreviews[fileName] = preview;

        RefreshStrip();
    }

    // Asks first: a tap meant to look at a photo should not lose it.
    private async void OnSnapPhotoTapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not string fileName || _isClosing)
            return;

        if (!await DisplayAlertAsync(AppResources.Camera_RemovePhotoTitle, AppResources.Camera_RemovePhotoBody, AppResources.Common_Remove, AppResources.Common_Keep))
            return;

        _snapPhotos.Remove(fileName);
        _handoverPreviews.Remove(fileName);
        _shotOrder.Remove(fileName);
        RefreshStrip();
        await _photoService.DeleteAsync(fileName);
    }

    private void RefreshStrip()
    {
        _strip.Clear();
        var total = ShownPhotoCount;

        // Saved and still being written together, in the order they were taken: a shot
        // keeps its place, and the heart its photo, whichever save finishes first.
        var saved = _snapPhotos.Select(f => (Order: OrderOf(f), FileName: (string?)f, Preview: _handoverPreviews.GetValueOrDefault(f)));
        var pending = _pendingShots.Select(s => (s.Order, FileName: (string?)null, s.Preview));
        foreach (var (_, fileName, preview) in saved.Concat(pending).OrderBy(e => e.Order))
            Add(fileName, preview);

        UpdateSnapCount();

        void Add(string? fileName, ImageSource? preview)
        {
            var i = _strip.Count;
            _strip.Add(new SnapThumb(fileName, preview,
                Loc.Format(i == 0 ? AppResources.Camera_ThumbMain : AppResources.Camera_Thumb, i + 1, total),
                IsPrimary: i == 0));
        }
    }

    private int OrderOf(string fileName) => _shotOrder.GetValueOrDefault(fileName, int.MaxValue);

    // What the strip shows: saved photos and those still being written.
    private int ShownPhotoCount => _snapPhotos.Count + _pendingShots.Count;

    private void UpdateSnapCount()
    {
        var count = ShownPhotoCount;
        SnapCountLabel.Text = count == 0 ? string.Empty : Loc.Format(AppResources.Camera_PhotoCount, count, AddItemViewModel.MaxPhotosPerItem);
        SemanticProperties.SetDescription(NextButton, count == 0
            ? AppResources.Camera_NextNoPhoto
            : Loc.Count(AppResources.Camera_NextWithPhotos, count));
    }

    // The picker covers this page, which stops the preview as it disappears; OnAppearing
    // starts it again when the picker closes. _isClosing stays false, so nothing is torn down.
    private async void OnPlaceTapped(object? sender, TappedEventArgs e)
    {
        if (_isClosing || _isPicking)
            return;

        _isPicking = true;
        try
        {
            var pick = await _placePicker.PickAsync(new PlacePickRequest(
                AppResources.Camera_WhereDoesItGo, null, _snapLocationId, AppResources.Common_PutItIn, AllowNone: true));
            if (pick is not null)
            {
                _snapLocationId = pick.LocationId;
                await ShowPlaceAsync();
            }
        }
        finally
        {
            _isPicking = false;
        }
    }

    private async Task ShowPlaceAsync()
    {
        try
        {
            var byId = (await _locationRepository.GetAllAsync()).ToDictionary(l => l.Id);
            if (_snapLocationId is int id && !byId.ContainsKey(id))
                _snapLocationId = null;

            var path = LocationPath.Of(_snapLocationId, byId);
            PlaceLabel.Text = path.Length == 0 ? AppResources.Common_NoLocation : Loc.Format(AppResources.Camera_Into, path);
            SemanticProperties.SetDescription(PlacePill, path.Length == 0 ? AppResources.Camera_WhereNoLocation : Loc.Format(AppResources.Camera_Where, path));
        }
        catch (Exception)
        {
            // Only the label; the item can still be made, and the form shows the place too.
            PlaceLabel.Text = AppResources.Camera_ChooseWhere;
        }
    }

    private async void OnNextClicked(object? sender, EventArgs e) => await NextAsync();

    // Next, or "Continue without the camera": this page gives way to the item form, which
    // takes over the photos — its own Cancel is what deletes them from here on. The form
    // is pushed first and this page taken out from under it after, so the page below
    // never shows in between (a location's edit form would take that as being left).
    private async Task NextAsync()
    {
        if (_isClosing)
            return;

        var wasLive = LiveLayer.IsVisible;
        _isClosing = true;
        await StopPreviewAsync();

        // A shot still being written goes with the others.
        await WaitForSavesAsync();

        try
        {
            await Shell.Current.GoToAsync(Routes.CreateFromSnap(_snapLocationId, _snapPhotos));
            Shell.Current.Navigation.RemovePage(this);
        }
        catch (Exception ex)
        {
            _isClosing = false;
            await DisplayAlertAsync(AppResources.Camera_CouldNotOpenForm, $"{AppResources.Error_TryAgain}\n\n{ex.Message}".TrimEnd(), AppResources.Common_OK);

            // Back to whatever was showing: a camera that would not open stays a message.
            if (wasLive)
                await ShowLiveAsync();
            else
                MessageLayer.IsVisible = true;
        }
    }

    private async Task CloseAsync(string? fileName)
    {
        if (_isClosing)
            return;

        // Set before the release so anything racing us — a shutter tap, a resume, a
        // capture callback — sees that this page is done and stays off the camera.
        _isClosing = true;
        await StopPreviewAsync();

        // Shell hands these back to the previous page's IQueryAttributable.
        var parameters = fileName is null
            ? new Dictionary<string, object>()
            : new Dictionary<string, object> { ["photoFileName"] = fileName };

        await Shell.Current.GoToAsync("..", parameters);
    }

    private async void OnWindowStopped(object? sender, EventArgs e) => await StopPreviewAsync();

    private async void OnWindowResumed(object? sender, EventArgs e)
    {
        // Only the live state owns the camera; a review in progress must survive
        // backgrounding untouched.
        if (_isClosing)
            return;

        if (LiveLayer.IsVisible)
            await ShowLiveAsync();

        // Back from the phone's settings with the permission granted. Only checked, never
        // asked for here: the prompt would come up on every return to the app.
        else if (MessageLayer.IsVisible && _needsPermission &&
                 await Permissions.CheckStatusAsync<Permissions.Camera>() == PermissionStatus.Granted)
            await StartAsync();
    }

    private void SetBusy(bool busy)
    {
        BusyIndicator.IsVisible = busy;
        BusyIndicator.IsRunning = busy;
    }
}

/// <summary>One thumbnail in the Snap strip, with what a screen reader says for it.</summary>
/// <remarks>FileName is null while the shot is still being written; Preview, a small copy
/// of the capture, shows until (and while) the saved file's thumbnail loads.</remarks>
public sealed record SnapThumb(string? FileName, ImageSource? Preview, string Description, bool IsPrimary);
