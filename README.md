# StokedUp

StokedUp is an Android inventory app built with C#, .NET MAUI, XAML, and SQLite. Use the Stokpile screen to add and track items, search by name, filter by category, and sort by name or expiration date.

## Development

Read the [MVVM and service-layer development standards](docs/architecture.md) for guidance on placing business rules, registering dependencies, coordinating SQLite transactions and testing changes.

## Prerequisites

- Install the .NET SDK version pinned in [global.json](global.json), currently `11.0.100`.
- Install Visual Studio with the **.NET Multi-platform App UI development** workload, including the Android SDK, JDK, and emulator tools.
- Set up an Android emulator or connect an Android device with USB debugging enabled. StokedUp supports Android 7.0 (API 24) and later.

From the repository root, install the pinned .NET workload set and restore the solution's NuGet packages.

```powershell
dotnet workload restore StokedUp/StokedUp.csproj
dotnet restore StokedUp.sln
```

## Run on Android

1. Open `StokedUp.sln` in Visual Studio and select **StokedUp** as the startup project.
2. Select your emulator or connected Android device and press **F5**.
3. The app opens on **Stokpile**. Tap **+**, enter an item name, select a category, and tap **Save**. Restart the app to confirm that the item persists.

To build and install a Debug APK from the command line, start an emulator or connect a device first. Then run the command below and open **StokedUp** on the device.

```powershell
dotnet build StokedUp/StokedUp.csproj -p:EmbedAssembliesIntoApk=true -t:Install
```

## Run tests

```powershell
dotnet test StokedUp.Tests/StokedUp.Tests.csproj
```

The tests run on your development machine and cover inventory validation, SQLite persistence and migrations, filtering, and sorting.

## Window size on Android and VirtualBox

Open StokedUp from the launcher. The app requests a full-size window to avoid
the Android 9 VirtualBox launcher's small floating window. Android controls the
final window size. The layout adapts to the space Android provides.

**Settings → Full screen** hides the Android system bars by default. Swipe from
the top or bottom edge to reveal them temporarily. Turning this option off keeps
the bars visible and preserves your preference across launches.

To verify startup, close the app and reopen it from the launcher without forcing
a window mode through ADB. Check the inventory, item form and Settings in both
portrait and landscape.

## Local data

SQLite stores inventory and categories in `stokedup.db3` in the app's private data directory. [LocalDatabase.cs](StokedUp/Data/LocalDatabase.cs) manages schema upgrades and data access.

The Android application ID is currently `com.example.stokedup`. Choose a permanent ID before the first public release.
