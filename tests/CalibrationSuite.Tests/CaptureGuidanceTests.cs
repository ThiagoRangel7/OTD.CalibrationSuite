using CalibrationSuite.Core;
using CalibrationSuite.Otd;
using Xunit;

namespace CalibrationSuite.Tests;

public class CaptureGuidanceTests
{
    private static ReportReading Reading(float x) => new(0, new(10, 20), new(x, 0), 0, "Pen");
    private static CaptureProgress State => new(1, 1, 20, default, new(20, 0), 0, false, "Captured.")
    {
        RequestedTilt = new(20, 0),
        AcceptedAtMs = 1000,
        AcceptedIndex = 0
    };

    [Theory]
    [InlineData(20, true, CaptureCue.Ready)]
    [InlineData(5, false, CaptureCue.Adjusting)]
    public void AcceptedFeedbackUsesTheNextRawTargetForReadiness(float x, bool ready, CaptureCue guideCue)
    {
        var feedback = CaptureFeedback.Resolve(State, Reading(x), 8, 1010);
        Assert.Equal(CaptureCue.Accepted, feedback.Cue);
        Assert.Equal(ready, feedback.PoseReady);
        Assert.Equal(guideCue, feedback.GuideCue);
    }

    [Theory]
    [InlineData(20, true, "Ready to retry")]
    [InlineData(5, false, "Try again")]
    public void RetryRetainsItsReasonAfterReturningToTheGate(float x, bool ready, string heading)
    {
        var feedback = CaptureFeedback.Resolve(State with
        {
            BurstStatus = CaptureBurstStatus.Retry,
            Message = "Pose left the tilt tolerance"
        }, Reading(x), 8, 1010);
        Assert.Equal(CaptureCue.Retry, feedback.Cue);
        Assert.Equal(ready, feedback.ReadyToRetry);
        Assert.Equal(heading, feedback.Heading);
        Assert.Contains("Pose", feedback.Hint);
    }

    [Fact]
    public void ZeroTiltIsAGatedTargetWhilePositionOnlyNeedsJustAPen()
    {
        var zero = State with
        {
            RequestedTilt = default(Point2),
            AcceptedAtMs = null
        };
        Assert.Equal(CaptureCue.Ready, CaptureFeedback.Resolve(zero, Reading(8), 8, 0).Cue);
        Assert.Equal(CaptureCue.Adjusting, CaptureFeedback.Resolve(zero, Reading(9), 8, 0).Cue);
        Assert.Equal(CaptureCue.Waiting, CaptureFeedback.Resolve(zero, null, 8, 0).Cue);
        var positionOnly = zero with
        {
            RequestedTilt = null
        };
        var feedback = CaptureFeedback.Resolve(positionOnly, Reading(0) with
        {
            Tilt = null
        }, 8, 0);
        Assert.True(feedback.PoseReady);
        Assert.Equal("Position only", feedback.Heading);
        Assert.False(CaptureFeedback.Resolve(State, Reading(20) with
        {
            Tilt = null
        }, 8, 2000).PoseReady);
    }
}
