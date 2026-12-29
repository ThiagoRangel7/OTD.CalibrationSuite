using System.Diagnostics;
using CalibrationSuite.Core;

namespace CalibrationSuite.Otd;

public sealed record CaptureProgress(int Index, int Captured, int Total, Point2 Target,
    int BurstSamples, bool Complete, string Problem = "")
{
    public CaptureBurstStatus BurstStatus
    {
        get; init;
    }
    public bool Active => BurstStatus == CaptureBurstStatus.Capturing;
    public bool Measured
    {
        get; init;
    }
    public int NewMeasurements
    {
        get; init;
    }
    public double BurstProgress
    {
        get; init;
    }
    public double BurstDurationMs
    {
        get; init;
    }
    public double? AcceptedAtMs
    {
        get; init;
    }
    public int? AcceptedIndex
    {
        get; init;
    }
    public bool UsesTilt => RequestedTilt != null;
    public bool? ReportsTilt
    {
        get; init;
    }
    public Point2? RequestedTilt
    {
        get; init;
    }
}

// The lock only joins UI commands with the serialized acquisition consumer. WPF never samples a burst.
public sealed class CaptureController(CaptureDraft draft)
{
    private readonly Lock sync = new();
    private readonly CaptureBurst burst = new(draft.Settings, draft.Geometry);
    private bool? reportsTilt;
    private (double Time, int Index)? accepted;
    public static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public void Read(ReportReading reading)
    {
        lock (sync)
        {
            if (draft.Complete)
                return;
            double time = reading.Timestamp * 1000.0 / Stopwatch.Frequency;
            if (reading.Kind == ReadingKind.Auxiliary)
            {
                burst.CheckTimeout(time);
                return;
            }
            if (reading is not { Kind: ReadingKind.Paired, Position: { } position })
            {
                burst.Reject(time, reading.Problem);
                return;
            }
            // OTD does not say whether a tablet reports tilt, so the first pen report decides for the session.
            if (reportsTilt == null)
            {
                reportsTilt = reading.Tilt.HasValue;
                if (reportsTilt == false)
                    draft.UsePositionOnly();
            }
            if (draft.UsesTilt && reading.Tilt == null)
            {
                burst.Reject(time, "No tilt in this report · Space retries");
                return;
            }

            var sample = burst.Add(time, position, reading.Tilt ?? default);
            if (sample == null)
                return;
            try
            {
                int index = draft.CurrentIndex;
                draft.Store(sample);
                accepted = (time, index);
            }
            catch (CalibrationException ex) { burst.Fail(ex.Message); }
        }
    }

    public bool Start(double now)
    {
        lock (sync)
            return !draft.Complete && burst.Start(draft.RequestedTilt, now);
    }

    public void Move(int poses)
    {
        lock (sync)
        {
            burst.Cancel();
            draft.Move(poses);
            accepted = null;
        }
    }

    public void Restart()
    {
        lock (sync)
        {
            burst.Cancel();
            draft.Restart();
            accepted = null;
        }
    }

    public void Stop()
    {
        lock (sync)
            burst.Cancel();
    }

    public CaptureProgress Snapshot(double now)
    {
        lock (sync)
        {
            burst.CheckTimeout(now);
            return new(draft.CurrentIndex, draft.CapturedCount, draft.Total, draft.CurrentTarget,
                burst.Count, draft.Complete, burst.Problem)
            {
                Measured = draft.Sample(draft.CurrentIndex) != null,
                NewMeasurements = draft.NewCount,
                BurstStatus = burst.Status,
                BurstProgress = burst.Progress,
                BurstDurationMs = burst.DurationMs,
                AcceptedAtMs = accepted?.Time,
                AcceptedIndex = accepted?.Index,
                ReportsTilt = reportsTilt,
                RequestedTilt = draft.RequestedTilt
            };
        }
    }
}
