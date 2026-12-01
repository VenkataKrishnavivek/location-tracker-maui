# Location Tracker

Location Tracker is a .NET MAUI application for Android and iOS. It records foreground locations with permission, stores them in SQLite, and displays their density on the native MAUI map. The built-in Golden Gate Park sample can be viewed without location permission.

## Run on Android

Install the .NET 10 SDK, the MAUI Android workload, Android SDK Platform 36, and JDK 21. Start an Android emulator with a Google APIs system image or attach a device. On Windows, use a plain checkout path such as `C:\dev\location-tracker-maui` for MAUI asset generation. You can also open `LocationTracker.slnx` in Visual Studio with the .NET MAUI workload.

```powershell
dotnet workload install maui-android
dotnet run --project LocationTracker/LocationTracker.csproj -f net10.0-android -p:TargetFrameworks=net10.0-android
```

To enable Google street tiles, enable **Maps SDK for Android** in a Google Cloud project. Restrict the key to `com.zibreelansari.locationtracker` and the SHA-1 fingerprint of the certificate that signs the APK. Save the key in `LocationTracker/Maps.local.props` and rebuild.

```xml
<Project>
  <PropertyGroup>
    <GoogleMapsApiKey>YOUR_RESTRICTED_ANDROID_KEY</GoogleMapsApiKey>
  </PropertyGroup>
</Project>
```

MSBuild fills the key placeholder in `Platforms/Android/AndroidManifest.xml`. Git ignores the local props file. Without a key, Android plots saved history on a grid and uses the bundled street map for the sample route. [Google Maps SDK key setup](https://developers.google.com/maps/documentation/android-sdk/get-api-key)

## Run on iOS

Install the .NET 10 SDK, the `maui-ios` workload, and the supported Xcode version on a Mac. Select an iOS simulator in Visual Studio Code with the .NET MAUI extension, or use Visual Studio on Windows with Pair to Mac. A physical device requires Apple signing. Apple MapKit supplies street tiles on iOS. [Microsoft MAUI installation guide](https://learn.microsoft.com/en-us/dotnet/maui/get-started/installation?view=net-maui-10.0)

## Use the app

1. Tap **Start tracking** and allow location access while using the app.
2. Move while the app is in the foreground. Valid, fresh location fixes are written to SQLite as they arrive. The app waits five seconds between location requests.
3. Tap **Stop tracking** to end the session. Moving the app to the background also stops it. Saved history loads when the app opens again.
4. Tap **Try sample** to see a simulated route. Tap **My history** to return to saved data. Use **Fit map** on the native map to frame the displayed locations.
5. With recording stopped, **Clear history** deletes saved records after confirmation.

## Implementation

`LocationRecorder` serializes location requests and writes. `LocationHistory` stores latitude, longitude, UTC timestamp, and reported horizontal accuracy. The map uses up to the latest 4,000 recorded fixes to keep redraws bounded. SQLite keeps the full history until it is cleared.

`DensityGrid` projects each location into Web Mercator and adds a distance-weighted contribution to nearby cells. Where contributions overlap, higher totals shift the color from blue through purple to orange and yellow. `HeatMap` presents these cells as geographic polygons on the .NET MAUI `Map` control. `OfflineHeatLayer` uses the same density calculation for the key-free Android view.
