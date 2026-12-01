namespace LocationTracker;

public sealed class LocationRecorder(LocationHistory history)
{
    private static readonly TimeSpan SampleDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FixTimeout = TimeSpan.FromSeconds(10);

    internal async Task RecordAsync(Action<LocationFix> onSaved, CancellationToken cancellationToken)
    {
        var request = new GeolocationRequest(GeolocationAccuracy.High, FixTimeout);
        var lastTimestamp = DateTimeOffset.MinValue;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var location = await Geolocation.Default.GetLocationAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            // Some providers hand back the same cached fix. Count each sensor timestamp only once.
            if (location is not null && location.Timestamp > lastTimestamp &&
                (DateTimeOffset.UtcNow - location.Timestamp).Duration() <= TimeSpan.FromSeconds(30) &&
                GeoPoint.IsValid(location.Latitude, location.Longitude))
            {
                var fix = new LocationFix
                {
                    Latitude = location.Latitude,
                    Longitude = location.Longitude,
                    RecordedAtUnixMilliseconds = location.Timestamp.ToUnixTimeMilliseconds(),
                    AccuracyMeters = location.Accuracy is double accuracy && double.IsFinite(accuracy) && accuracy >= 0
                        ? accuracy : null
                };
                await history.SaveAsync(fix);
                lastTimestamp = location.Timestamp;
                onSaved(fix);
            }

            // A single loop serializes sensor requests and SQLite writes.
            await Task.Delay(SampleDelay, cancellationToken);
        }
    }
}
