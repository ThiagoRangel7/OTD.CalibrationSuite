namespace CalibrationSuite.Core;

public enum CaptureBurstStatus
{
    Idle, Capturing, Accepted, Retry
}

// Driven by monotonic ingress times, in milliseconds. The caller serializes commands/reports.
public sealed class CaptureBurst(CaptureSettings settings, SourceGeometry geometry)
{
    private readonly List<(Point2 Position, Point2 Tilt)> samples = [];
    private Point2? requested;
    private double started, first, last;
    public CaptureBurstStatus Status { get; private set; }
    public bool Active => Status == CaptureBurstStatus.Capturing;
    public int Count => samples.Count;
    public double DurationMs => samples.Count == 0 ? 0 : Math.Max(0, last - first);
    public double Progress => Math.Min(1, Math.Min((double)Count / settings.MinSamplesPerCapture, DurationMs / settings.CaptureWindowMs));
    // Why the last attempt failed, as shown beside the crosshair.
    public string Problem { get; private set; } = "";

    public bool Start(Point2? tiltTarget, double now)
    {
        if (Active)
            return false;
        requested = tiltTarget;
        started = first = last = now;
        samples.Clear();
        Status = CaptureBurstStatus.Capturing;
        return true;
    }

    public void Cancel()
    {
        Status = CaptureBurstStatus.Idle;
        samples.Clear();
    }

    public void Fail(string problem)
    {
        Status = CaptureBurstStatus.Retry;
        samples.Clear();
        Problem = problem;
    }

    public void Reject(double time, string problem)
    {
        if (Active && time >= started)
            Fail(problem);
    }

    public void CheckTimeout(double now)
    {
        if (!Active)
            return;
        if (now - last > settings.ReportGapTimeoutMs)
            Fail("Report gap · return the pen, then Space");
        else if (now - started > settings.CaptureTimeoutMs)
            Fail("Too few reports or too little time · Space retries");
    }

    public CalibrationSample? Add(double time, Point2 position, Point2 tilt)
    {
        if (!Active || time < started)
            return null; // Reports queued before the key press cannot enter the burst.
        CheckTimeout(time);
        if (!Active)
            return null;
        if (requested is { } target && !OrientationGuidance.WithinTolerance(tilt, target, settings.TiltTolerance))
        {
            Fail("Pose moved outside tolerance · Space retries");
            return null;
        }
        if (samples.Count == 0)
            first = time;
        last = time;
        samples.Add((position, tilt)); // Identical events still count.
        if (time - first < settings.CaptureWindowMs || samples.Count < settings.MinSamplesPerCapture)
            return null;

        // Every report contributes to the medians and percentiles; outliers are not trimmed.
        var medianPosition = Median(samples.Select(sample => sample.Position));
        var medianTilt = Median(samples.Select(sample => sample.Tilt));
        double position95 = Length95(samples.Select(sample => geometry.ToMillimeters(sample.Position - medianPosition)));
        double tilt95 = Length95(samples.Select(sample => sample.Tilt - medianTilt));
        if (!double.IsFinite(position95) || !double.IsFinite(tilt95)
            || position95 > settings.PositionStabilityMm || tilt95 > settings.TiltStability)
        {
            Fail("Too much movement · hold still, then Space");
            return null;
        }
        Status = CaptureBurstStatus.Accepted;
        return new(medianPosition, medianTilt);
    }

    private static Point2 Median(IEnumerable<Point2> points) => new(Median(points.Select(p => p.X)), Median(points.Select(p => p.Y)));

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : sorted[middle - 1] / 2 + sorted[middle] / 2;
    }

    // Nearest rank: one-based position ceil(0.95 * count) in sorted order.
    private static double Length95(IEnumerable<Point2> offsets)
    {
        double[] sorted = [.. offsets.Select(offset => Math.Sqrt(Point2.Dot(offset, offset))).Order()];
        return sorted[(int)Math.Ceiling(0.95 * sorted.Length) - 1];
    }
}
