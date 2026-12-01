using Microsoft.Maui.Maps.Handlers;

namespace LocationTracker;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder()
            .UseMauiApp<App>()
            .UseMauiMaps()
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<HeatMap, MapHandler>());

        builder.Services.AddSingleton(_ => new LocationHistory(GetDatabasePath()));
        builder.Services.AddSingleton<LocationRecorder>();
        return builder.Build();
    }

    private static string GetDatabasePath()
    {
        var folder = Directory.CreateDirectory(Path.Combine(FileSystem.AppDataDirectory, "LocationHistory"));
#if IOS
        // Exclude the recording folder and its SQLite sidecar files from Apple device backups.
        using var url = Foundation.NSUrl.FromFilename(folder.FullName);
        using var excluded = Foundation.NSNumber.FromBoolean(true);
        if (!url.SetResource(Foundation.NSUrl.IsExcludedFromBackupKey, excluded, out var error))
        {
            System.Diagnostics.Debug.WriteLine(error);
        }
#endif
        return Path.Combine(folder.FullName, "location-history.db");
    }
}
