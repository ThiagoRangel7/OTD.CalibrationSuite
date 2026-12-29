# Decisions and limits

The code and its tests define what the app does. This file keeps what they cannot show: why, and where it stops.

## Decisions

### Tilt targets are fixed reported values

Every crosshair asks for the same tilts, starting at the tablet's own (0°, 0°). Nobody can judge exactly what upright is: on a Huion Kamvas 13 (Gen 3), what felt perpendicular was reported as about (5°, −10°), and neither OTD nor the app adds an offset. The app does not need to know. Capture and correction both use the reported tilt, so an offset that is always there cancels out.

### Measurements are kept, not turned into a formula

Each crosshair keeps the error measured at each tilt, and the filter blends between them. One formula for the whole screen would need fewer captures. In a simulation it was slightly better when tilt caused the same error everywhere, and clearly worse when that error changed across the screen. Which case real tablets match is [still unknown](https://github.com/ThiagoRangel7/OTD.CalibrationSuite/issues/1).

### A pen at the edge stays at the edge

Past the edge of the screen the pen reports exactly 0 or the maximum. Correcting that would put menus, scroll bars and corners out of reach, so these values stay as they are, at the cost of a small jump at the very last count. This was seen at all four edges of a Kamvas 13 (Gen 3).

### Poses are held, one burst each

Recording while the pen rolls around a fixed tip sounded faster, but the tip slides on the glass. A steady hold is easier to get right.

### OTD owns settings and storage

You paste the calibration into OTD, which saves it in the profile and includes it in backups and presets. The app never reads or writes OTD settings. OTD has no supported way for a filter to add its own button or window.

### Millimeters and degrees on screen, raw units in the data

Positions use OTD's own conversion, from the tablet's size and maximum values. OTD treats reported tilt as degrees without converting it, so the app does too. The filter works on raw reports, so calibration data stays raw and nothing is rounded.

### The Calibrator builds OTD from source

It rebuilds pen reports with OTD's own classes, and OTD's Windows release has no separate libraries to reference. The filter uses the published plugin package instead. For 0.6.8.1, that package was built from a later commit than the release tag, but the interfaces the filter uses are the same.

### No compatibility code or outdated docs

Nothing has been released, so code and the calibration data format change without versions or migration. What no longer applies is deleted, because Git keeps it.

## Limits

- **It is an approximation.** The error is looked up at the position the tablet reports. Where the error is large or changes quickly, a small part of it remains.
- **It cannot check your aim.** Capture rejects movement and wrong tilts, but not a tip that is held steadily in the wrong place.
- **Only one program can use OTD's debug reports at a time.** Debugging is a single switch for all of OTD, so closing its tablet debugger also stops a capture.
- **OTD sends no time or sequence number with a report.** The app uses the arrival time and cannot notice reports lost before that.
- **Tablets with the same name share an OTD profile.** The filter rejects data for a tablet of another size, but cannot tell two equal tablets or two pens apart.
- **Automatic checks use made-up data.** They say nothing about accuracy on a real tablet.
