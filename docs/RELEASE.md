# Release preparation

The project is unreleased. Local candidates are ready for final device workflow review; publication still requires explicit authorization.

## Scope

Windows x64, OTD 0.6.8.1, and one display tablet with aligned full-digitizer/full-screen mapping. Absolute pen position is required; paired tilt is optional. Guidance uses reported coordinates, and position-only capture asks for the user's normal grip. [README](../README.md) covers setup and use.

Common OTD interfaces do not establish broad hardware accuracy. Check reachable targets, stable sampling, usable coverage, and actual correction on each supported setup. Physical-angle certification is not a release gate.

## Prepare archives

```powershell
dotnet restore CalibrationSuite.slnx --locked-mode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Package-Release.ps1
```

`packaging/metadata.json` sets the version and output directory, currently `artifacts/releases/0.1.0.0`.

| Output | Contents |
| --- | --- |
| `CalibrationSuite.zip` | Filter/Core/NTS DLLs, metadata, and licenses at ZIP root |
| `CalibrationSuite.Calibrator.Windows.zip` | Complete Windows x64 app and notices; requires .NET 10 Windows Desktop runtime |
| `CalibrationSuite.Source.zip` | Working-tree source/build inputs and exact upstream source ZIP |
| `CalibrationSuite.json` | Registry metadata with versioned download URL and actual filter ZIP hash |
| `SHA256SUMS.txt` | Checksums of all three archives |

Packaging does not install, publish, create a tag, or change OTD settings. The generated download URL works only after uploading the exact ZIP to the matching versioned release. Registry metadata stays outside the ZIP to avoid a self-referential hash. Package identity and stable ZIP filename are `CalibrationSuite`; the displayed filter name is **Calibration Suite**.

For offline source preparation, copy `third-party/OpenTabletDriver-source.zip` from the source archive to `artifacts/otd-<commit>.zip`, using the commit in `dependencies/otd/source.json`. SDK and NuGet dependencies are still required. OTD DLLs remain separate so compatible modified builds can replace them. Retain MIT, LGPL/GPL, and all dependency notices/source inputs.

## Automated checks

Require clean locked restores, warning-free Debug/Release builds, and passing synthetic tests. Tests cover capture/copy/correction with and without tilt, fixed tilt targets, invalid-data identity fallback, report preservation/order, and actual OTD Plugin Manager install/update/removal in temporary data directories. Settings serialization covers destination-profile isolation, Save/backup/restore, bypass retention, and clear-to-identity.

Run the [visual checker](../README.md#development-checks) for normal/small/high-DPI layouts, all directions/cues, tolerance-circle gates, reused views, and keyboard/mouse/touch handling. Inspect the renders. Confirm archive contents and checksums. These checks do not mutate the installed daemon or establish physical accuracy.

## Final device check

1. Install the candidate filter through Plugin Manager and restart OTD. Extract the complete Calibrator ZIP into a fresh directory, launch it, and verify connection/full-screen placement.
2. Capture a 2 × 2 position-only dataset. Exercise retry, Backspace, restart, Esc/resume, review, pose/node recapture, discard, accept, and copy. Confirm earlier accepted data survives unfinished or discarded work.
3. Paste into the intended profile and Save. Compare enabled/bypassed correction at captured and intermediate positions. Restart OTD, confirm persistence, then test settings/preset backup, clear, and restore. Check the Calibrator close reminder before and after copying.
4. On a tilt-capable tablet, repeat with reported-coordinate targets, starting at reported `(0, 0)`. Check reachable targets, contact responsiveness, and correction between sampled tilts and near coverage boundaries. Verify pen/mouse/touch cannot activate capture controls.
5. Check disconnect and display/DPI-change recovery. Review broader monitor configurations where available; changed digitizer geometry requires new capture.

Record observed behavior and limitations; no invented accuracy threshold is required. Calibrator updates use a fresh extraction directory; removal deletes that directory. Filter update/removal stays in OTD Plugin Manager, and saved data stays in OTD.

After device review and publication authorization, commit the reviewed source, create the versioned release with all archives/checksums, and submit generated metadata to `OpenTabletDriver/Plugin-Repository`. A public repository alone is not a binary release or registry listing.

## Verification record

On 2026-12-28, with OTD 0.6.8.1 and .NET 10, Debug and Release builds passed without warnings, each with 185 non-live tests. WPF/input checks, locked restore, the transitive dependency audit, and release packaging also passed. All 69 WPF renders matched the previous version byte for byte, and the read-only live check connected to an installed OTD 0.6.8.1 daemon. Capture and correction have not been tried on the device since the move.

On 2026-12-29, tilt targets changed from offsets around a measured reference to fixed reported values. Debug and Release builds passed without warnings, each with 186 non-live tests, and the WPF/input checks passed. The new targets have not been tried on the device.

Final device review and publication remain pending.
