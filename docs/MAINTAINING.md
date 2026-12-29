# Maintaining

## Build and debug

The solution opens in Visual Studio with the **.NET desktop development** workload, and in VS Code with the recommended extensions. [tasks.json](../.vscode/tasks.json) and [launch.json](../.vscode/launch.json) hold the build, test and debug commands.

To debug the filter:

1. Build Debug and install `artifacts/filter-package/Debug/CalibrationSuite.zip` in OTD. It includes the symbols.
2. Restart OTD and attach to `OpenTabletDriver.Daemon`. In Visual Studio, choose managed .NET debugging.
3. Break in `CalibrationFilter.Consume` and move the pen. To reach `Initialize`, attach before pressing Apply in OTD.

Keep a mouse at hand: pausing the daemon also pauses the tablet.

OTD's source is in `artifacts/otd-source` after a build. Its UX and Daemon projects are only in the archive next to it.

## Checks

```powershell
dotnet test tests/CalibrationSuite.Tests -c Release --filter 'Category!=LiveDaemon'
```

```powershell
dotnet run --project scripts/VisualChecks -c Release
```

```powershell
dotnet run --project scripts/PerformanceChecks -c Release
```

The visual checks also write images to `artifacts/visual-checks`. Look at them after changing the interface.

`CALIBRATION_LIVE_OTD=1` turns on a read-only test against the OTD that is running.

## Update OTD

1. Set the commit, checksum and version in [source.json](../dependencies/otd/source.json), `BuildDate` in [Directory.Build.targets](../dependencies/otd/Directory.Build.targets), the plugin package version in [CalibrationSuite.Filter.csproj](../src/CalibrationSuite.Filter/CalibrationSuite.Filter.csproj), and `SupportedDriverVersion` in [metadata.json](../packaging/metadata.json).
2. Copy the project files and `Upstream.props` from the new source without editing them. The build checks the project files against the source.
3. Restore once with `-p:RestoreLockedMode=false` and review the changed lock files. Packaging stops if a new dependency has a license it does not know.
4. Run every check and the device check. A report type the Calibrator does not know ends a capture, so its OTD version must match the installed one.

## Release

1. Set `PluginVersion` in [metadata.json](../packaging/metadata.json).
2. Create the archives, checksums and plugin registry entry in `artifacts/releases/<version>`:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Package-Release.ps1
   ```

3. Do the device check with those archives.
4. Create the GitHub release `v<version>`, say what was tested and on which tablet, and upload all of them. The registry entry points to that address.
5. Submit `CalibrationSuite.json` to `OpenTabletDriver/Plugin-Repository`.

The OTD libraries are LGPL. Keep them as separate files that can be replaced, and always publish the source archive with the app. It contains the exact OTD source. To build from that archive without downloading OTD again, copy `third-party/OpenTabletDriver-source.zip` to `artifacts/otd-<commit>.zip`, with the commit from `source.json`.

## Device check

1. Extract the app into a new folder and install the filter. Check that the capture screen covers the tablet.
2. Capture a 2 × 2 grid without tilt. Try the arrow keys, starting over, leaving and resuming, capturing a pose and a node again, and discarding.
3. Capture with tilt. Check that every target can be reached and that the readings follow the pen while it touches.
4. Compare before and after across the screen: between crosshairs, near the edges, at tilts between and beyond the captured ones, and while touching and lifting the pen.
5. Paste into OTD and save. Compare with the filter on and off, restart OTD, and restore a settings backup.
6. Unplug the tablet and change the display scale during a capture. Resume afterwards.
7. Add what you saw to [Tablet results](https://github.com/ThiagoRangel7/OTD.CalibrationSuite/issues/3).
