using SQLite;

namespace LocationTracker;

public sealed class LocationFix
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public long RecordedAtUnixMilliseconds { get; set; }
    public double? AccuracyMeters { get; set; }

    [Ignore]
    internal GeoPoint Position => new(Latitude, Longitude);
}

internal sealed record HistorySnapshot(int Count, IReadOnlyList<LocationFix> RecentFixes);

public sealed class LocationHistory
{
    internal const int MapLimit = 4_000;
    private readonly SQLiteAsyncConnection _database;
    private readonly SemaphoreSlim _initializing = new(1, 1);
    private volatile bool _initialized;

    public LocationHistory(string databasePath)
    {
        _database = new SQLiteAsyncConnection(databasePath);
    }

    internal async Task<HistorySnapshot> ReadAsync()
    {
        var database = await OpenAsync().ConfigureAwait(false);
        var count = 0;
        var recent = new List<LocationFix>();
        await database.RunInTransactionAsync(connection =>
        {
            var fixes = connection.Table<LocationFix>();
            count = fixes.Count();
            recent = fixes.OrderByDescending(fix => fix.Id).Take(MapLimit).ToList();
        }).ConfigureAwait(false);
        recent.Reverse();
        return new HistorySnapshot(count, recent);
    }

    internal async Task SaveAsync(LocationFix fix)
    {
        var database = await OpenAsync().ConfigureAwait(false);
        await database.InsertAsync(fix).ConfigureAwait(false);
    }

    internal async Task ClearAsync()
    {
        var database = await OpenAsync().ConfigureAwait(false);
        await database.DeleteAllAsync<LocationFix>().ConfigureAwait(false);
    }

    private async Task<SQLiteAsyncConnection> OpenAsync()
    {
        if (!_initialized)
        {
            await _initializing.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_initialized)
                {
                    await _database.CreateTableAsync<LocationFix>().ConfigureAwait(false);
                    _initialized = true;
                }
            }
            finally
            {
                _initializing.Release();
            }
        }

        return _database;
    }
}
