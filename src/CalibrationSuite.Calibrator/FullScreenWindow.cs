using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CalibrationSuite.Otd;

namespace CalibrationSuite.Calibrator;

// Covers the tablet's screen while OTD sends raw reports. Pointer input is ignored, so the pen
// can touch anywhere, and the cursor is hidden: it would be one more mark beside the tip.
public abstract class FullScreenWindow : Window
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(15) };
    private bool positioned;
    protected AcquisitionSession Acquisition { get; }
    public event Action? GeometryChanged;

    protected FullScreenWindow(AcquisitionSession acquisition, DisplayGeometry display, string title)
    {
        Acquisition = acquisition;
        SetResourceReference(StyleProperty, typeof(Window));
        Background = Ui.Brush("#101A28");
        Title = "Calibration Suite — " + title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Cursor = Cursors.None;
        PreviewMouseDown += Ignore;
        PreviewMouseUp += Ignore;
        PreviewMouseMove += Ignore;
        PreviewMouseWheel += Ignore;
        PreviewStylusDown += Ignore;
        PreviewStylusUp += Ignore;
        PreviewStylusMove += Ignore;
        PreviewStylusSystemGesture += Ignore;
        PreviewTouchDown += Ignore;
        PreviewTouchUp += Ignore;
        PreviewTouchMove += Ignore;
        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        Stylus.SetIsTouchFeedbackEnabled(this, false);
        DpiChanged += (_, _) => { if (positioned) Dispatcher.BeginInvoke(() => GeometryChanged?.Invoke()); };
        SourceInitialized += (_, _) => display.Place(this);
        ContentRendered += (_, _) => { display.Place(this); positioned = true; Render(); timer.Start(); Activate(); Focus(); };
        SizeChanged += (_, _) => Refresh();
        timer.Tick += (_, _) => Refresh();
        Closed += (_, _) => timer.Stop();
        PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            Press(e.Key, e.IsRepeat);
            Refresh();
        };
        PreviewKeyUp += (_, e) => e.Handled = true;
    }

    protected abstract void Render();
    protected abstract void Press(Key key, bool repeated);

    private void Refresh()
    {
        if (positioned)
            Render();
    }

    private static void Ignore(object? sender, InputEventArgs e) => e.Handled = true;
}
