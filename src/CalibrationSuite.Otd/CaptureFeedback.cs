using CalibrationSuite.Core;

namespace CalibrationSuite.Otd;

public enum CaptureCue
{
    Waiting, Adjusting, Ready, Capturing, Accepted, Retry
}

public sealed record CaptureFeedback(CaptureCue Cue, string Symbol, string Heading, string Hint)
{
    public bool PoseReady
    {
        get; init;
    }
    public bool ReadyToRetry => Cue == CaptureCue.Retry && PoseReady;
    public CaptureCue GuideCue => Cue == CaptureCue.Accepted
        ? PoseReady ? CaptureCue.Ready : CaptureCue.Adjusting
        : Cue;

    public static CaptureFeedback Resolve(CaptureProgress state, ReportReading? reading, double tolerance, double now)
    {
        bool available = reading is { Kind: ReadingKind.Paired, Position: not null };
        bool ready = available && (state.RequestedTilt is not { } target
            || reading!.Tilt is { } tilt && OrientationGuidance.WithinTolerance(tilt, target, tolerance));
        CaptureFeedback Feedback(CaptureCue cue, string symbol, string heading, string hint) =>
            new(cue, symbol, heading, hint)
            {
                PoseReady = ready
            };

        if (state.Active)
            return Feedback(CaptureCue.Capturing, "◷", "Capturing", "Hold the nib and pen still");
        if (state.BurstStatus == CaptureBurstStatus.Retry)
            return Feedback(CaptureCue.Retry, "↻", ready ? "Ready to retry" : "Try again", state.Problem);
        if (state.AcceptedAtMs is { } accepted && now >= accepted && now - accepted < 850)
            return Feedback(CaptureCue.Accepted, "✓", "Captured", "Next pose · Space when ready");
        if (!available)
            return Feedback(CaptureCue.Waiting, "…", "Waiting for pen", reading == null ? "Return the nib · progress is kept" : reading.Problem);
        if (ready && state.Measured)
            return Feedback(CaptureCue.Ready, "◎", "Already measured", "Space measures this pose again");
        if (ready && !state.UsesTilt)
            return Feedback(CaptureCue.Ready, "◎", "Position only", "Use your normal grip · Space to capture");
        return ready ? Feedback(CaptureCue.Ready, "◎", "Pose ready", "Nib on crosshair · Space to capture")
            : Feedback(CaptureCue.Adjusting, "↗", "Adjust the pen", reading!.Tilt == null ? "Tilt missing · return the pen" : "Arrow tip inside the amber circle");
    }
}
