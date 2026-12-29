# Calibration Suite for OpenTabletDriver

Makes the cursor on a display tablet land under the pen tip. A Windows app measures how far the reported position is from points on the screen, at several pen tilts. An OpenTabletDriver (OTD) filter then corrects the position while you draw.

There is no release yet, and an update may need a new calibration.

## What you need

- Windows and one display tablet working in OTD. The full tablet area must cover the full screen, without rotation.
- The OTD version named by `SupportedDriverVersion` in [metadata.json](packaging/metadata.json).
- The .NET SDK version in [global.json](global.json), to build it.

## Build and start

The first build downloads its dependencies.

```powershell
dotnet build CalibrationSuite.slnx -c Release
```

```powershell
dotnet run --project src/CalibrationSuite.Calibrator -c Release --no-build
```

## Install the filter

1. In OTD, open **Plugins → Plugin Manager → Install plugin...** and select `artifacts/filter-package/Release/CalibrationSuite.zip`.
2. Restart OTD.
3. In your tablet's profile, open **Filters** and enable **Calibration Suite**. Put it before any filter that changes position or tilt.

Install a newer version the same way.

## Calibrate

1. Close OTD's tablet debugger. Other filters can stay on: the app reads the pen before they run.
2. Move the app to the tablet screen and choose **Calibrate**.
3. At each crosshair, put the pen tip on the center and tilt the pen until the arrow is inside the circle. Follow the arrow even if the pen does not look upright at zero: [the reported tilt is what counts](docs/DECISIONS.md#tilt-targets-are-fixed-reported-values). Press **Space** and hold still.
4. In the review, choose **Compare Before / After** and move the pen around the screen. The corrected mark should sit under the tip. Capture any bad pose again.
5. Accept and copy the calibration. In OTD, paste it into the filter's **Calibration data** and **Save**.

The app forgets everything when it closes. OTD keeps the pasted calibration, and its settings backups and presets include it.

If the tablet reports no tilt, the app captures positions only. Hold the pen as you normally do: one correction then covers every pen angle.

## More

- [Decisions](docs/DECISIONS.md): why it works this way, and its limits.
- [Maintaining](docs/MAINTAINING.md): debugging, checks, OTD updates and releases.
- [Issues](https://github.com/ThiagoRangel7/OTD.CalibrationSuite/issues): open work.
- [Tablet results](https://github.com/ThiagoRangel7/OTD.CalibrationSuite/issues/3): what was seen on real tablets. Add yours there.

Calibration Suite is [MIT licensed](LICENSE). Third-party components keep their own licenses.
