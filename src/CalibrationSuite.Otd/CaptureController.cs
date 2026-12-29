using System.Diagnostics;
using CalibrationSuite.Core;

namespace CalibrationSuite.Otd;

public sealed record CaptureProgress(int Index, int Captured, int Total, Point2 Target, RequestedPose Pose,
    int BurstSamples, bool Complete, string Message)
{
    public CaptureBurstStatus BurstStatus
    {
        get; init;
    }
    public bool Active => BurstStatus == CaptureBurstStatus.Capturing;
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
    public bool UsesTilt
    {
        get; init;
    }
    public bool? ReportsTilt
    {
        get; init;
    }
    public Point2? ReferenceTilt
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
                burst.Reject(time, reading.Status);
                return;
            }
            if (reportsTilt == null)
            {
                reportsTilt = reading.Tilt.HasValue;
                if (reportsTilt == false)
                    draft.UsePositionOnly();
            }
            if (draft.UsesTilt && reading.Tilt == null)
            {
                burst.Reject(time, "Tilt missing from pen report");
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
            catch (CalibrationException ex) { burst.Cancel(ex.Message, retry: true); }
        }
    }

    public bool Start(double now)
    {
        lock (sync)
            return !draft.Complete && burst.Start(draft.RequestedTilt, now);
    }

    public void Previous()
    {
        lock (sync)
        {
            burst.Cancel("Previous pose — press Space to replace its measurement.");
            draft.Previous();
            accepted = null;
        }
    }

    public void Restart()
    {
        lock (sync)
        {
            burst.Cancel("Capture restarted — press Space when ready.");
            draft.Restart();
            accepted = null;
        }
    }

    public void Stop()
    {
        lock (sync)
            burst.Cancel("Burst cancelled. Completed measurements are preserved.");
    }

    public CaptureProgress Snapshot(double now)
    {
        lock (sync)
        {
            burst.CheckTimeout(now);
            return new(draft.CurrentIndex, draft.CapturedCount, draft.Total, draft.CurrentTarget, draft.CurrentPose,
                burst.Count, draft.Complete, burst.Message)
            {
                BurstStatus = burst.Status,
                BurstProgress = burst.Progress,
                BurstDurationMs = burst.DurationMs,
                AcceptedAtMs = accepted?.Time,
                AcceptedIndex = accepted?.Index,
                UsesTilt = draft.UsesTilt,
                ReportsTilt = reportsTilt,
                ReferenceTilt = draft.ReferenceTilt,
                RequestedTilt = draft.RequestedTilt
            };
        }
    }
}
