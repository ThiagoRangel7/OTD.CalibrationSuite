using CalibrationSuite.Core;
using OpenTabletDriver.Desktop.RPC;
using OpenTabletDriver.Plugin.Tablet;

namespace CalibrationSuite.Otd;

public enum ReadingKind
{
    Paired, Auxiliary, Rejected
}
// Problem says why a report was rejected, as shown beside the crosshair.
public sealed record ReportReading(long Timestamp, Point2? Position, Point2? Tilt, uint? Pressure, string Problem = "",
    ReadingKind Kind = ReadingKind.Paired, string? ReportType = null);

public static class ReportReadingFactory
{
    public static ReportReading Read(DebugReportData data, long timestamp)
    {
        object? report;
        try
        {
            report = data.ToObject();
        }
        catch (Exception ex) { throw new InvalidOperationException($"Cannot reconstruct OTD report '{data.Path}'. Check installed parser/plugins and OTD logs: {ex.Message}", ex); }
        if (report is not IDeviceReport deviceReport)
            throw new InvalidOperationException($"Reconstructed '{data.Path}' is not an OTD device report.");
        return Read(deviceReport, timestamp);
    }

    public static ReportReading Read(IDeviceReport report, long timestamp)
    {
        Point2? position = (report as IAbsolutePositionReport)?.Position;
        Point2? tilt = (report as ITiltReport)?.Tilt;
        uint? pressure = (report as ITabletReport)?.Pressure;
        var (kind, problem) = report switch
        {
            OutOfRangeReport or IProximityReport { NearProximity: false } => (ReadingKind.Rejected, "Pen left range · return it, then Space"),
            IEraserReport { Eraser: true } => (ReadingKind.Rejected, "Use the nib, not the eraser"),
            _ when position == null && tilt == null => (ReadingKind.Auxiliary, ""),
            _ when position == null => (ReadingKind.Rejected, "This report has no pen position"),
            _ when position is { IsFinite: false } || tilt is { IsFinite: false } => (ReadingKind.Rejected, "Invalid reading · return the pen, then Space"),
            _ => (ReadingKind.Paired, "")
        };
        return new(timestamp, position, tilt, pressure, problem, kind, report.GetType().FullName);
    }
}
