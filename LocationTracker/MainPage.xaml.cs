using System.Diagnostics;

namespace LocationTracker;

public partial class MainPage : ContentPage
{
    private readonly LocationHistory _history;
    private readonly LocationRecorder _recorder;
    private readonly List<GeoPoint> _storedPoints = [];
    private readonly HeatMap? _nativeMap;
    private readonly OfflineHeatLayer? _offlineLayer;
    private readonly GraphicsView? _offlineView;
    private readonly Image? _offlineMapImage;
    private CancellationTokenSource? _recording;
    private int _savedCount;
    private bool _loaded;
    private bool _busy;
    private bool _showSample;
    private bool _recordedThisSession;
    private bool _paused;
    private bool _wideLayout;
    private string? _notice;

    public MainPage(LocationHistory history, LocationRecorder recorder)
    {
        InitializeComponent();
        _history = history;
        _recorder = recorder;

        if (HasNativeMapProvider())
        {
            _nativeMap = new HeatMap();
            MapHost.Add(_nativeMap);
        }
        else
        {
            _offlineMapImage = new Image { Source = "sample_map.png", Aspect = Aspect.AspectFit, IsVisible = false };
            _offlineLayer = new OfflineHeatLayer();
            _offlineView = new GraphicsView { Drawable = _offlineLayer, InputTransparent = true };
            MapHost.Add(_offlineMapImage);
            MapHost.Add(_offlineView);
            MapHost.SizeChanged += (_, _) => RefreshMap(fit: false);
        }

        RefreshMap(fit: false);
        RefreshControls();
    }

    private static bool HasNativeMapProvider()
    {
#if GOOGLE_MAPS_CONFIGURED || IOS
        return true;
#else
        return false;
#endif
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded && !_busy)
        {
            await LoadHistoryAsync();
        }
    }

    protected override void OnDisappearing()
    {
        StopRecording();
        base.OnDisappearing();
    }

    internal void StopRecording()
    {
        if (_recording is { IsCancellationRequested: false } session)
        {
            session.Cancel();
            RefreshControls();
        }
    }

    private async Task LoadHistoryAsync()
    {
        _busy = true;
        _notice = null;
        RefreshControls();
        try
        {
            var snapshot = await _history.ReadAsync();
            _savedCount = snapshot.Count;
            _storedPoints.Clear();
            _storedPoints.AddRange(snapshot.RecentFixes.Select(fix => fix.Position));
            _loaded = true;
            RefreshMap(fit: true);
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            _notice = "Could not load local history. Tap Retry to try again.";
        }
        finally
        {
            _busy = false;
            RefreshControls();
        }
    }

    private async void OnTrackingClicked(object? sender, EventArgs e)
    {
        if (_busy)
        {
            return;
        }

        if (_recording is not null)
        {
            StopRecording();
            return;
        }

        if (!_loaded)
        {
            await LoadHistoryAsync();
            return;
        }

        using var session = new CancellationTokenSource();
        _recording = session;
        _recordedThisSession = false;
        _paused = false;
        _notice = "Checking location permission…";
        RefreshControls();

        try
        {
            var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (permission != PermissionStatus.Granted)
            {
                permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            session.Token.ThrowIfCancellationRequested();
            if (permission != PermissionStatus.Granted)
            {
                _notice = "Allow location access in device settings to record.";
                return;
            }

            _showSample = false;
            _notice = "Waiting for a location fix…";
            RefreshMap(fit: true);
            RefreshControls();
            await _recorder.RecordAsync(OnFixSaved, session.Token);
        }
        catch (OperationCanceledException) when (session.IsCancellationRequested)
        {
            _paused = true;
            _notice = "Tracking paused. Tap Start tracking to record again.";
        }
        catch (PermissionException)
        {
            _notice = "Allow location access in device settings to record.";
        }
        catch (FeatureNotEnabledException)
        {
            _notice = "Turn on device location services, then try again.";
        }
        catch (FeatureNotSupportedException)
        {
            _notice = "Location services are unavailable on this device.";
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            _notice = "Tracking stopped. Check location access and try again.";
        }
        finally
        {
            _recording = null;
            RefreshControls();
        }
    }

    private void OnFixSaved(LocationFix fix)
    {
        _savedCount++;
        _storedPoints.Add(fix.Position);
        if (_storedPoints.Count > LocationHistory.MapLimit)
        {
            _storedPoints.RemoveAt(0);
        }

        RefreshMap(fit: !_recordedThisSession);
        _recordedThisSession = true;
        _notice = "Locations stay on this device.";
        RefreshControls();
    }

    private void OnSampleClicked(object? sender, EventArgs e)
    {
        _showSample = !_showSample;
        _notice = null;
        RefreshMap(fit: true);
        RefreshControls();
    }

    private void OnFitClicked(object? sender, EventArgs e) => RefreshMap(fit: true);

    private async void OnClearClicked(object? sender, EventArgs e)
    {
        if (_busy || _recording is not null || _savedCount == 0)
        {
            return;
        }

        _busy = true;
        RefreshControls();
        try
        {
            var confirmed = await DisplayAlertAsync(
                "Clear history?",
                "Delete all recorded locations from this device?",
                "Delete",
                "Cancel");
            if (confirmed)
            {
                await _history.ClearAsync();
                _savedCount = 0;
                _storedPoints.Clear();
                _paused = false;
                _notice = "Recorded history cleared.";
                RefreshMap(fit: true);
            }
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            _notice = "Could not clear local history. Try again.";
        }
        finally
        {
            _busy = false;
            RefreshControls();
        }
    }

    private async void OnMapCreditTapped(object? sender, TappedEventArgs e)
    {
        await Launcher.Default.TryOpenAsync(new Uri("https://www.openstreetmap.org/copyright"));
    }

    private void RefreshMap(bool fit)
    {
        var points = _showSample ? SampleRoute.Points : _storedPoints;
        _nativeMap?.Show(points, fit);
        var showStreetMap = false;
        if (_offlineLayer is not null)
        {
            var streetMap = GeoViewport.Sample;
            showStreetMap = points.Count > 0 && points.All(streetMap.Contains);
            var fillStreetMap = false;
            if (showStreetMap && MapHost.Width > 0 && MapHost.Height > 0)
            {
                // Use the same crop for the image and the heat layer. Fit the whole image
                // when filling the screen would cut off any saved locations.
                var croppedMap = streetMap.ResizeToAspect(MapHost.Width / MapHost.Height, crop: true);
                fillStreetMap = points.All(croppedMap.Contains);
            }

            _offlineLayer.Points = points;
            _offlineLayer.ShowStreetMap = showStreetMap;
            _offlineLayer.FillStreetMap = fillStreetMap;
            _offlineMapImage!.Aspect = fillStreetMap ? Aspect.AspectFill : Aspect.AspectFit;
            _offlineMapImage.IsVisible = showStreetMap;
            _offlineView!.Invalidate();
        }

        MapTitle.Text = _showSample ? "Park route" : "My history";
        if (_showSample || showStreetMap)
        {
            MapDescription.Text = "Golden Gate Park · San Francisco";
        }
        else
        {
            MapDescription.Text = _nativeMap is null
                ? "Configure Google Maps for street tiles"
                : "On-device records";
        }

        MapCredit.IsVisible = showStreetMap;
        FitButton.IsVisible = _nativeMap is not null;
        FitButton.IsEnabled = points.Count > 0;
        EmptyState.IsVisible = _loaded && points.Count == 0;
    }

    private void RefreshControls()
    {
        var recording = _recording is not null;
        var stopping = _recording?.IsCancellationRequested == true;
        if (stopping)
        {
            StateText.Text = "Stopping";
            TrackingButton.Text = "Stopping…";
        }
        else if (recording)
        {
            StateText.Text = _recordedThisSession ? "Recording" : "Locating";
            TrackingButton.Text = "Stop tracking";
        }
        else
        {
            StateText.Text = _busy ? "Working" : "Ready";
            if (_showSample)
            {
                StateText.Text = "Preview";
            }
            else if (_paused)
            {
                StateText.Text = "Paused";
            }

            TrackingButton.Text = _loaded || _busy ? "Start tracking" : "Retry";
        }

        StateDot.Color = Color.FromArgb(recording && _recordedThisSession ? "#90E0B0" : "#D0B9F2");
        TrackingButton.IsEnabled = !_busy && !stopping;
        SampleButton.Text = _showSample ? "My history" : "View park map";
        SampleButton.IsEnabled = !_busy && !recording;
        ClearButton.IsVisible = !_showSample && _savedCount > 0;
        ClearButton.IsEnabled = !_busy && !recording;

        if (_showSample)
        {
            DetailText.Text = $"{SampleRoute.Points.Count:N0} simulated locations";
        }
        else if (_savedCount > LocationHistory.MapLimit)
        {
            DetailText.Text = $"Showing latest {LocationHistory.MapLimit:N0} of {_savedCount:N0} locations";
        }
        else
        {
            var unit = _savedCount == 1 ? "location" : "locations";
            DetailText.Text = $"{_savedCount:N0} saved {unit}";
        }

        var defaultNotice = _showSample
            ? "Preview locations stay separate from your history."
            : "Locations stay on this device.";
        NoticeText.Text = _notice ?? defaultNotice;
    }

    private void OnScreenSizeChanged(object? sender, EventArgs e)
    {
        var useWide = Screen.Width >= 660;
        if (useWide == _wideLayout)
        {
            return;
        }

        _wideLayout = useWide;
        Grid.SetColumnSpan(MapFrame, useWide ? 1 : 2);
        Grid.SetColumnSpan(SummaryPanel, useWide ? 1 : 2);
        Grid.SetColumn(SummaryPanel, useWide ? 1 : 0);
        Grid.SetRow(SummaryPanel, useWide ? 1 : 2);
        SummaryPanel.WidthRequest = useWide ? 310 : -1;
    }
}
