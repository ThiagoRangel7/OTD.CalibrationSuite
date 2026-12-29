using System.Windows.Input;
using CalibrationSuite.Core;
using CalibrationSuite.Otd;

namespace CalibrationSuite.Calibrator;

public sealed class CaptureWindow : FullScreenWindow
{
    private readonly CaptureView view;
    private readonly CaptureController capture;
    private bool confirmingRestart;

    public CaptureWindow(AcquisitionSession acquisition, CaptureController capture, CaptureDraft draft, string tabletName, DisplayGeometry display)
        : base(acquisition, display, "capture")
    {
        this.capture = capture;
        Content = view = new(draft.Settings, draft.Geometry, tabletName);
        Closed += (_, _) => { capture.Stop(); acquisition.Cancel(); };
    }

    protected override void Press(Key key, bool repeated)
    {
        // Holding an arrow browses the poses; every other key acts once per press.
        if (repeated && key is not (Key.Left or Key.Right))
            return;
        if (confirmingRestart)
        {
            confirmingRestart = false;
            if (key == Key.R)
                capture.Restart();
            return;
        }
        switch (key)
        {
            case Key.Escape:
                Close();
                break;
            case Key.Space:
                capture.Start(CaptureController.Now);
                break;
            case Key.Left:
                capture.Move(-1);
                break;
            case Key.Right:
                capture.Move(1);
                break;
            case Key.R:
                capture.Stop();
                confirmingRestart = capture.Snapshot(CaptureController.Now).NewMeasurements > 0;
                break;
        }
    }

    protected override void Render()
    {
        double now = CaptureController.Now;
        var state = capture.Snapshot(now);
        if (state.Complete)
        {
            Acquisition.Cancel("Capture complete. Review the candidate before accepting.");
            Close();
            return;
        }
        view.Update(state, Acquisition.Latest, now, confirmingRestart);
    }
}
